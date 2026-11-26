"""End-to-end scenarios and concurrency checks against a running development stack; Python 3.10+."""

import argparse
import base64
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from dataclasses import asdict, dataclass, field
from datetime import datetime, timedelta, timezone
import hashlib
import hmac
from http.client import HTTPException
import json
import os
from pathlib import Path
import subprocess
import sys
import threading
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener
from uuid import UUID, uuid4


EMPTY_ID = str(UUID(int=0))
PROJECT_ROOT = Path(__file__).resolve().parents[1]
HEALTH_PATHS = ("identity", "events", "reservations", "orders", "payments")


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, request, file, code, message, headers, new_url):
        return None


@dataclass
class Response:
    status: int | None
    body: object
    elapsed_ms: float
    started_at: float
    headers: dict = field(default_factory=dict)


def open_url(url, data, headers, method, timeout):
    opener = build_opener(ProxyHandler({}), NoRedirect())
    return opener.open(Request(url, data, headers, method=method), timeout=timeout)


def request(method, url, payload=None, timeout=15, token=None, headers=None):
    data = None if payload is None else json.dumps(payload).encode("utf-8")
    headers = {"Accept": "application/json", **(headers or {})}
    if data is not None:
        headers["Content-Type"] = "application/json"
    if token:
        headers["Authorization"] = f"Bearer {token}"
    started = time.perf_counter()
    response_headers = {}
    try:
        try:
            response = open_url(url, data, headers, method, timeout)
        except HTTPError as error:
            response = error
        with response:
            text = response.read().decode("utf-8", errors="replace")
            try:
                body = json.loads(text) if text else None
            except json.JSONDecodeError:
                body = text[:1000]
            status = response.code
            response_headers = {k.lower(): v for k, v in response.headers.items()}
    except (URLError, TimeoutError, OSError, HTTPException) as error:
        status, body = None, str(error)
    return Response(status, body, (time.perf_counter() - started) * 1000, started, response_headers)


def api_data(response):
    if isinstance(response.body, dict) and "data" in response.body:
        return response.body["data"]
    return response.body


def utc_text(value):
    return value.isoformat().replace("+00:00", "Z")


def mint_token(signing_key, user_id=None, role="customer"):
    """A development token signed with the local JWT key, so hundreds of users need no sign-up."""
    def encode(raw):
        return base64.urlsafe_b64encode(raw).rstrip(b"=").decode()

    now = int(time.time())
    header = {"alg": "HS256", "typ": "JWT"}
    claims = {
        "iss": "ticketing-identity", "aud": "ticketing", "sub": user_id or str(uuid4()),
        "name": "test bot", "role": role, "iat": now, "nbf": now, "exp": now + 3600,
    }
    signed = ".".join(encode(json.dumps(part).encode()) for part in (header, claims))
    signature = hmac.new(signing_key.encode(), signed.encode(), hashlib.sha256).digest()
    return f"{signed}.{encode(signature)}"


class ReservationTests:
    def __init__(self, args):
        self.args = args
        self.checks = []
        self.fixtures = []
        self.races = []
        self._admin_token = None

    def check(self, name, passed, detail=""):
        self.checks.append({"name": name, "passed": bool(passed), "detail": detail})
        print(f"{'PASS' if passed else 'FAIL'} | {name}{': ' + detail if detail else ''}", flush=True)
        return bool(passed)

    def call(self, method, path, payload=None, token=None, headers=None):
        return request(method, self.args.url + path, payload, self.args.timeout, token, headers)

    def require_status(self, name, response, expected):
        if response.status != expected:
            raise RuntimeError(f"{name}: expected {expected}, got {response.status}: {response.body}")
        return response

    def expect(self, name, response, expected):
        detail = f"HTTP {response.status}; expected {expected}"
        if response.status != expected:
            detail += f"; response={response.body}"
        return self.check(name, response.status == expected, detail)

    def customer(self):
        return mint_token(self.args.signing_key)

    def admin(self):
        if self._admin_token is None:
            response = self.require_status("Admin login", self.call("POST", "/api/auth/login", {
                "email": self.args.admin_email, "password": self.args.admin_password}), 200)
            self._admin_token = response.body["token"]
        return self._admin_token

    def reserve(self, ticket_ids, token=None):
        return self.call("POST", "/api/reservations", {"ticketIds": ticket_ids},
                         token if token is not None else self.customer())

    # ------------------------------------------------------------------ fixtures

    def create_event(self, purpose, seats=1):
        fixture = {
            "name": f"reservation-test-{purpose}-{uuid4().hex}",
            "venue": "Reservation test fixture",
            "startDate": utc_text(datetime.now(timezone.utc) + timedelta(days=2)),
        }
        response = self.require_status("Create test event", self.call(
            "POST", "/api/events/create",
            {**fixture, "ticket": {"ticketQuantity": seats, "price": 100}}, self.admin()), 201)
        fixture["id"] = str(UUID(api_data(response)["id"]))
        self.fixtures.append(fixture)
        return fixture

    def update_event(self, fixture, status, start_date=None):
        payload = {key: fixture[key] for key in ("id", "name", "venue", "startDate")}
        payload["status"] = status  # EventStatus: Draft=0, Published=1, Cancelled=2.
        if start_date is not None:
            payload["startDate"] = start_date
        self.require_status("Update test event", self.call(
            "PUT", "/api/events/update", payload, self.admin()), 200)

    def get_tickets(self, fixture):
        response = self.require_status("List test tickets", self.call(
            "GET", f"/api/events/{fixture['id']}/tickets"), 200)
        return [str(UUID(ticket["id"])) for ticket in api_data(response)]

    def published_event(self, purpose, seats=1):
        fixture = self.create_event(purpose, seats)
        self.update_event(fixture, 1)
        return fixture, self.get_tickets(fixture)

    def seat_states(self, event_id):
        response = self.require_status("Read seat states", self.call(
            "GET", f"/api/reservations/events/{event_id}/seats"), 200)
        return {seat["ticketId"]: seat["status"] for seat in response.body}

    # ------------------------------------------------------------------ concurrency

    def burst(self, count, action):
        """Runs action(index) on many threads that are released at the same moment."""
        barrier = threading.Barrier(count + 1)

        def contender(index):
            try:
                barrier.wait(timeout=max(30, self.args.timeout))
                return action(index)
            except threading.BrokenBarrierError:
                return Response(None, "Start barrier timed out", 0, time.perf_counter())

        with ThreadPoolExecutor(max_workers=count) as executor:
            futures = [executor.submit(contender, index) for index in range(count)]
            try:
                barrier.wait(timeout=max(30, self.args.timeout))
            except threading.BrokenBarrierError:
                barrier.abort()
            return [future.result() for future in futures]

    def database_state(self, ticket_id):
        ticket_id = str(UUID(ticket_id))
        sql = f"""
            SELECT json_build_object(
                'reservations', COALESCE((SELECT json_agg(json_build_object(
                    'holdId', "HoldId", 'userId', "UserId", 'status', "Status"))
                    FROM "Reservations" WHERE "TicketId" = '{ticket_id}'::uuid), '[]'::json),
                'inventories', COALESCE((SELECT json_agg(json_build_object(
                    'status', "Status", 'version', "Version"))
                    FROM "TicketInventories" WHERE "TicketId" = '{ticket_id}'::uuid), '[]'::json)
            );
        """
        command = [self.args.docker_command, "compose"]
        if self.args.compose_project:
            command += ["-p", self.args.compose_project]
        command += ["exec", "-T", "reservation-db", "psql", "-U", "reservationapp",
                    "-d", "reservationdb", "-tA", "-v", "ON_ERROR_STOP=1", "-c", sql]
        completed = subprocess.run(command, cwd=PROJECT_ROOT, capture_output=True, text=True, timeout=30)
        if completed.returncode:
            raise RuntimeError(f"Database verification failed: {completed.stderr.strip()[:1000]}")
        return json.loads(completed.stdout.strip())

    def verify_database(self, ticket_id, winner=None):
        if not self.args.verify_db:
            return
        try:
            state = self.database_state(ticket_id)
            reservations, inventories = state["reservations"], state["inventories"]
            if winner is None:
                passed = not reservations and not inventories
            else:
                passed = (
                    len(reservations) == 1 and len(inventories) == 1
                    and reservations[0]["status"] == 0
                    and reservations[0]["holdId"] == winner["holdId"]
                    and reservations[0]["userId"] == winner["userId"]
                    and inventories[0]["status"] == 1
                    and inventories[0]["version"] == 1
                )
            self.check("PostgreSQL state", passed, f"ticket={ticket_id}; {state}")
        except (OSError, ValueError, RuntimeError, subprocess.TimeoutExpired) as error:
            self.check("PostgreSQL state", False, str(error))

    def run_race(self, round_number):
        fixture, tickets = self.published_event(f"race-{round_number}")
        ticket_id = tickets[0]
        participants = self.args.concurrency
        users = [str(uuid4()) for _ in range(participants)]
        tokens = [mint_token(self.args.signing_key, user) for user in users]
        race_started = datetime.now(timezone.utc)

        outcomes = self.burst(participants, lambda i: self.reserve([ticket_id], tokens[i]))

        statuses = Counter(response.status for response in outcomes)
        spread_ms = (max(r.started_at for r in outcomes) - min(r.started_at for r in outcomes)) * 1000
        self.check(f"Race round {round_number} ({participants} users, 1 seat)",
                   statuses == Counter({201: 1, 409: participants - 1}),
                   f"{dict(statuses)}; client start spread={spread_ms:.1f}ms")
        failures = [asdict(r) for r in outcomes if r.status not in (201, 409)]
        for response in failures[:3]:
            print(f"Unexpected response | {response}", flush=True)
        self.races.append({
            "ticketId": ticket_id, "statuses": {str(k): v for k, v in statuses.items()},
            "startSpreadMs": spread_ms,
            "maxLatencyMs": max(r.elapsed_ms for r in outcomes),
            "unexpectedResponses": failures,
        })

        winners = [i for i, response in enumerate(outcomes) if response.status == 201]
        if len(winners) != 1:
            if self.args.verify_db:
                self.check("PostgreSQL state", False, "Cannot match a unique successful response.")
            return
        index = winners[0]
        winner = outcomes[index].body
        valid = False
        try:
            expires = datetime.fromisoformat(winner["expiresAt"].replace("Z", "+00:00"))
            ttl = (expires - race_started).total_seconds()
            valid = (
                UUID(winner["holdId"]).int != 0
                and winner["eventId"] == fixture["id"]
                and winner["userId"] == users[index]
                and winner["status"] == "Pending"
                and [item["ticketId"] for item in winner["items"]] == [ticket_id]
                and self.args.hold_seconds - 10 <= ttl
                <= self.args.hold_seconds + self.args.timeout + spread_ms / 1000
            )
        except (KeyError, TypeError, ValueError, AttributeError):
            pass
        self.check("Winning hold payload and lifetime", valid, str(winner))
        self.expect("Same user repeats request", self.reserve([ticket_id], tokens[index]), 409)
        self.expect("Another user requests held seat", self.reserve([ticket_id]), 409)
        if valid:
            self.verify_database(ticket_id, winner)
        elif self.args.verify_db:
            self.check("PostgreSQL state", False, "Success payload invalid; cannot match winner.")

    # ------------------------------------------------------------------ scenarios

    def run_access_rules(self):
        event = {"name": "x", "venue": "x", "startDate": utc_text(datetime.now(timezone.utc)),
                 "ticket": {"ticketQuantity": 1, "price": 1}}
        self.expect("Anonymous cannot create events", self.call("POST", "/api/events/create", event), 401)
        self.expect("Customer cannot create events",
                    self.call("POST", "/api/events/create", event, self.customer()), 403)
        self.expect("Anonymous cannot hold seats",
                    self.call("POST", "/api/reservations", {"ticketIds": [str(uuid4())]}), 401)
        forged = mint_token("not-the-real-key-" * 3, role="admin")
        self.expect("Forged token is rejected", self.call("POST", "/api/events/create", event, forged), 401)

        email = f"bot-{uuid4().hex}@example.test"
        password = uuid4().hex
        account = {"email": email, "displayName": "Test Bot", "password": password}
        registered = self.call("POST", "/api/auth/register", account)
        self.expect("Register", registered, 201)
        self.expect("Duplicate email", self.call("POST", "/api/auth/register", account), 409)
        self.expect("Wrong password", self.call(
            "POST", "/api/auth/login", {"email": email, "password": "wrong-password"}), 401)
        if registered.status == 201:
            self.check("Registration never grants admin", registered.body["user"]["role"] == "customer")
            self.expect("Own profile", self.call("GET", "/api/auth/me", token=registered.body["token"]), 200)

    def run_hold_rules(self):
        fixture, seats = self.published_event("holds", seats=10)

        first = self.customer()
        held = self.require_status("Hold first seat", self.reserve(seats[:1], first), 201).body
        self.expect("Overlapping multi-seat request fails", self.reserve(seats[:2]), 409)
        self.check("Failed multi-seat request holds nothing", seats[1] not in self.seat_states(fixture["id"]))
        self.expect("Other user cannot read the hold",
                    self.call("GET", f"/api/reservations/{held['holdId']}", token=self.customer()), 404)
        self.expect("Other user cannot cancel the hold",
                    self.call("DELETE", f"/api/reservations/{held['holdId']}", token=self.customer()), 404)
        self.expect("Owner cancels", self.call(
            "DELETE", f"/api/reservations/{held['holdId']}", token=first), 204)
        self.expect("Released seat can be held again", self.reserve(seats[:1]), 201)

        hoarder = self.customer()
        outcomes = self.burst(8, lambda i: self.reserve([seats[2 + i]], hoarder))
        statuses = Counter(r.status for r in outcomes)
        self.check("One user, parallel requests: a single hold", statuses == Counter({201: 1, 409: 7}),
                   str(dict(statuses)))

        self.expect("More seats than allowed", self.reserve(seats[:7]), 422)

        _, other = self.published_event("holds-other")
        self.expect("Seats from two events", self.reserve([seats[1], other[0]]), 422)

    def run_business_rules(self):
        unknown = str(uuid4())
        self.expect("Unknown ticket", self.reserve([unknown]), 404)
        self.expect("Empty ticket ID", self.reserve([EMPTY_ID]), 422)
        self.expect("No seats", self.reserve([]), 400)
        self.expect("Malformed ticket GUID", self.reserve(["not-a-guid"]), 400)
        self.verify_database(unknown)

        fixture = self.create_event("rules")
        self.expect("Draft event ticket list", self.call(
            "GET", f"/api/events/{fixture['id']}/tickets"), 422)
        self.update_event(fixture, 1)
        ticket_id = self.get_tickets(fixture)[0]
        self.update_event(fixture, 0)
        self.expect("Draft event reservation", self.reserve([ticket_id]), 422)
        self.update_event(fixture, 2)
        self.expect("Cancelled event reservation", self.reserve([ticket_id]), 422)
        self.update_event(fixture, 1, utc_text(datetime.now(timezone.utc) - timedelta(days=1)))
        self.expect("Started event reservation", self.reserve([ticket_id]), 422)
        self.update_event(fixture, 1)
        self.require_status("Delete own rules fixture", self.call(
            "DELETE", f"/api/events/delete/{fixture['id']}", token=self.admin()), 200)
        self.expect("Deleted event reservation", self.reserve([ticket_id]), 404)
        self.expect("Deleted event ticket list", self.call(
            "GET", f"/api/events/{fixture['id']}/tickets"), 404)
        self.verify_database(ticket_id)

    def wait_for_order(self, order_id, token):
        deadline = time.monotonic() + self.args.saga_timeout
        while True:
            response = self.call("GET", f"/api/orders/{order_id}", token=token)
            if response.status == 200 and response.body["status"] != "Pending":
                return response.body
            if time.monotonic() >= deadline:
                return response.body if isinstance(response.body, dict) else {}
            time.sleep(0.4)

    def wait_for_seats(self, event_id, ticket_ids, expected):
        deadline = time.monotonic() + self.args.saga_timeout
        while True:
            states = self.seat_states(event_id)
            if all(states.get(t, "available") == expected for t in ticket_ids):
                return True
            if time.monotonic() >= deadline:
                return False
            time.sleep(0.4)

    def order(self, hold_id, payment, token, key):
        return self.call("POST", "/api/orders", {"holdId": hold_id, "paymentToken": payment},
                         token, {"Idempotency-Key": key})

    def run_successful_purchase(self):
        fixture, seats = self.published_event("purchase", seats=3)
        buyer = self.customer()
        hold = self.require_status("Hold seats to buy", self.reserve(seats[:2], buyer), 201).body

        self.expect("Order without Idempotency-Key", self.call(
            "POST", "/api/orders", {"holdId": hold["holdId"], "paymentToken": "tok_success"}, buyer), 422)
        self.expect("Order for someone else's hold",
                    self.order(hold["holdId"], "tok_success", self.customer(), uuid4().hex), 404)

        key = uuid4().hex
        count = 20
        outcomes = self.burst(count, lambda _: self.order(hold["holdId"], "tok_success", buyer, key))
        statuses = Counter(r.status for r in outcomes)
        ids = {r.body.get("id") for r in outcomes if r.status == 202}
        replayed = sum(r.headers.get("idempotent-replayed") == "true" for r in outcomes)
        if not self.check(f"{count} parallel requests, one Idempotency-Key: one order",
                          statuses == Counter({202: count}) and len(ids) == 1 and replayed == count - 1,
                          f"{dict(statuses)}; distinct orders={len(ids)}; replayed={replayed}"):
            if len(ids) != 1:
                return
        order_id = ids.pop()

        result = self.wait_for_order(order_id, buyer)
        self.check("Saga completes the order",
                   result.get("status") == "Completed" and bool(result.get("ticketCode"))
                   and result.get("totalAmount") == 200, str(result))
        self.check("Bought seats are sold", self.wait_for_seats(fixture["id"], seats[:2], "sold"))
        self.expect("Same key, different body",
                    self.order(hold["holdId"], "tok_declined", buyer, key), 422)
        self.expect("Second order for the same hold",
                    self.order(hold["holdId"], "tok_success", buyer, uuid4().hex), 409)
        self.expect("Sold seat cannot be held", self.reserve(seats[:1]), 409)
        self.expect("Sold hold cannot be cancelled",
                    self.call("DELETE", f"/api/reservations/{hold['holdId']}", token=buyer), 409)
        self.expect("Other user cannot read the order",
                    self.call("GET", f"/api/orders/{order_id}", token=self.customer()), 404)

    def run_failed_payments(self):
        fixture, seats = self.published_event("declined", seats=3)
        for index, payment in enumerate(("tok_declined", "tok_insufficient", "tok_timeout")):
            buyer = self.customer()
            hold = self.require_status("Hold seat", self.reserve([seats[index]], buyer), 201).body
            created = self.require_status(
                "Create order", self.order(hold["holdId"], payment, buyer, uuid4().hex), 202)
            result = self.wait_for_order(created.body["id"], buyer)
            self.check(f"{payment}: order fails",
                       result.get("status") == "Failed" and not result.get("ticketCode")
                       and bool(result.get("failureReason")), str(result.get("failureReason")))
            self.check(f"{payment}: seat returns to sale",
                       self.wait_for_seats(fixture["id"], [seats[index]], "available"))
            self.expect(f"{payment}: seat can be held again", self.reserve([seats[index]]), 201)

    def run_live_updates(self):
        fixture, seats = self.published_event("stream")
        url = f"{self.args.url}/api/reservations/events/{fixture['id']}/stream"
        try:
            with open_url(url, None, {"Accept": "text/event-stream"}, "GET", self.args.timeout) as stream:
                received, event = [], None
                deadline = time.monotonic() + self.args.timeout
                while time.monotonic() < deadline and not received:
                    line = stream.readline().decode().strip()
                    if line.startswith("event:"):
                        event = line.split(":", 1)[1].strip()
                        if event == "ready":
                            self.require_status("Hold watched seat", self.reserve(seats), 201)
                    elif line.startswith("data:") and event == "seats":
                        received = json.loads(line.split(":", 1)[1])
            self.check("Seat change arrives on the event stream",
                       received == [{"ticketId": seats[0], "status": "held"}], str(received))
        except (URLError, TimeoutError, OSError, HTTPException, ValueError) as error:
            self.check("Seat change arrives on the event stream", False, str(error))

    def run_expiry(self):
        fixture, seats = self.published_event("expiry")
        self.require_status("Hold seat to expire", self.reserve(seats), 201)
        print(f"Waiting about {self.args.hold_seconds}s for the hold to expire...", flush=True)
        deadline = time.monotonic() + self.args.hold_seconds + 20
        while seats[0] in self.seat_states(fixture["id"]) and time.monotonic() < deadline:
            time.sleep(1)
        self.check("Expired seat returns to sale", seats[0] not in self.seat_states(fixture["id"]))
        self.expect("Expired seat can be held again", self.reserve(seats), 201)

    def run(self):
        print(f"Target | {self.args.url}", flush=True)
        for name in HEALTH_PATHS:
            self.require_status(f"{name} health", self.call("GET", f"/health/{name}"), 200)
        self.verify_event_api()
        response = self.call("GET", f"/internal/holds/{uuid4()}")
        self.require_status("Gateway must block internal endpoints", response, 403)
        self.check("Gateway blocks internal endpoints", True, "HTTP 403")
        self.run_access_rules()
        for round_number in range(1, self.args.rounds + 1):
            self.run_race(round_number)
        self.run_hold_rules()
        self.run_business_rules()
        self.run_successful_purchase()
        self.run_failed_payments()
        self.run_live_updates()
        if self.args.check_expiry:
            self.run_expiry()

    def verify_event_api(self):
        response = self.call("GET", "/api/events")
        if response.status != 200 or not isinstance(api_data(response), list):
            raise RuntimeError(
                f"EventService API was not found at {self.args.url}/api/events (HTTP {response.status}). "
                "Expected a JSON event list. Check --url; this address may belong to a different application."
            )

    def cleanup(self):
        """Soft deletes the events this run created, so they do not clutter the catalog."""
        for fixture in self.fixtures:
            self.call("DELETE", f"/api/events/delete/{fixture['id']}", token=self._admin_token)


def positive_number(value):
    number = int(value)
    if number < 1:
        raise argparse.ArgumentTypeError("Must be at least 1.")
    return number


def base_url(value):
    parsed = urlsplit(value)
    if parsed.scheme not in ("http", "https") or not parsed.netloc or parsed.query or parsed.fragment:
        raise argparse.ArgumentTypeError("Provide an HTTP(S) base URL without query or fragment.")
    return value.rstrip("/")


def read_env_file(path):
    values = {}
    if path.is_file():
        for line in path.read_text(encoding="utf-8-sig").splitlines():
            key, separator, value = line.partition("=")
            if separator and not key.lstrip().startswith("#"):
                values[key.strip()] = value.strip().strip('"')
    return values


def parse_arguments(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", type=base_url,
                        help="Gateway address. Default: http://localhost:<GATEWAY_PORT or 8080>.")
    parser.add_argument("--env-file", type=Path, default=PROJECT_ROOT / ".env")
    parser.add_argument("--concurrency", type=positive_number, default=50)
    parser.add_argument("--rounds", type=positive_number, default=1)
    parser.add_argument("--timeout", type=positive_number, default=15)
    parser.add_argument("--saga-timeout", type=positive_number, default=30,
                        help="Seconds to wait for an order to finish.")
    parser.add_argument("--check-expiry", action="store_true",
                        help="Also wait for a hold to expire; use a short RESERVATION_LIFETIME_SECONDS.")
    parser.add_argument("--keep-fixtures", action="store_true", help="Do not delete the created events.")
    parser.add_argument("--verify-db", action="store_true", help="Read PostgreSQL via Docker Compose psql.")
    parser.add_argument("--docker-command", default="docker", help="Docker executable name or full path.")
    parser.add_argument("--compose-project", help="Compose project name, if not the default.")
    parser.add_argument("--report", type=Path, help="Optional JSON report destination.")
    args = parser.parse_args(argv)
    if args.concurrency < 2 or args.concurrency > 500:
        parser.error("--concurrency must be between 2 and 500.")
    if args.rounds > 100:
        parser.error("--rounds must not exceed 100.")

    # Real environment variables win over the file.
    env = {**read_env_file(args.env_file), **os.environ}
    args.url = args.url or f"http://localhost:{env.get('GATEWAY_PORT') or 8080}"
    args.signing_key = env.get("JWT_SIGNING_KEY")
    args.admin_email = env.get("ADMIN_EMAIL") or "admin@example.com"
    args.admin_password = env.get("ADMIN_PASSWORD")
    args.hold_seconds = int(env.get("RESERVATION_LIFETIME_SECONDS") or 600)
    if not args.signing_key or not args.admin_password:
        parser.error("JWT_SIGNING_KEY and ADMIN_PASSWORD are required (.env file or environment).")
    return args


def main():
    args = parse_arguments()
    runner = ReservationTests(args)
    setup_error = None
    try:
        runner.run()
    except (RuntimeError, OSError, ValueError, KeyError, TypeError) as error:
        setup_error = str(error)
        print(f"ERROR | Setup/API contract: {setup_error}", flush=True)
    if not args.keep_fixtures and runner.fixtures:
        runner.cleanup()
    failures = sum(not check["passed"] for check in runner.checks)
    print(f"\nResult: {'ERROR (test not completed)' if setup_error else ('FAIL' if failures else 'PASS')}")
    print(f"Checks: {len(runner.checks)}; failed: {failures}; setup error: {bool(setup_error)}")
    if not args.verify_db:
        print("SKIP | PostgreSQL checks. HTTP results alone do not prove database consistency.")
    if not args.check_expiry:
        print("SKIP | Hold expiry (--check-expiry).")
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps({
            "checks": runner.checks, "fixtures": runner.fixtures, "races": runner.races,
            "target": args.url,
            "databaseVerified": args.verify_db and setup_error is None and failures == 0,
            "setupError": setup_error,
        }, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"Report | {args.report.resolve()}")
    return 2 if setup_error else (1 if failures else 0)


if __name__ == "__main__":
    sys.exit(main())
