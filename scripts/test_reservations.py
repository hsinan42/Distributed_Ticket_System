"""Development API scenarios and concurrent reservation checks; Python 3.10+."""

import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from dataclasses import asdict, dataclass
from datetime import datetime, timedelta, timezone
from http.client import HTTPException
import json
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


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, request, file, code, message, headers, new_url):
        return None


@dataclass
class Response:
    status: int | None
    body: object
    elapsed_ms: float
    started_at: float


def request(method, url, payload=None, timeout=15):
    data = None if payload is None else json.dumps(payload).encode("utf-8")
    headers = {"Accept": "application/json"}
    if data is not None:
        headers["Content-Type"] = "application/json"
    started = time.perf_counter()
    try:
        opener = build_opener(ProxyHandler({}), NoRedirect())
        try:
            response = opener.open(Request(url, data, headers, method=method), timeout=timeout)
        except HTTPError as error:
            response = error
        with response:
            text = response.read().decode("utf-8", errors="replace")
            try:
                body = json.loads(text) if text else None
            except json.JSONDecodeError:
                body = text[:1000]
            status = response.code
    except (URLError, TimeoutError, OSError, HTTPException) as error:
        status, body = None, str(error)
    return Response(status, body, (time.perf_counter() - started) * 1000, started)


def api_data(response):
    if isinstance(response.body, dict) and "data" in response.body:
        return response.body["data"]
    return response.body


def utc_text(value):
    return value.isoformat().replace("+00:00", "Z")


class ReservationTests:
    def __init__(self, args):
        self.args = args
        self.checks = []
        self.fixtures = []
        self.races = []
        self.skipped_checks = []

    def check(self, name, passed, detail):
        self.checks.append({"name": name, "passed": bool(passed), "detail": detail})
        print(f"{'PASS' if passed else 'FAIL'} | {name}: {detail}", flush=True)

    def event_request(self, method, path, payload=None):
        return request(method, self.args.event_url + path, payload, self.args.timeout)

    def reserve(self, ticket_id, user_id=None):
        return request(
            "POST", self.args.reservation_url + "/api/reservations",
            {"ticketId": ticket_id, "userId": user_id if user_id is not None else str(uuid4())},
            self.args.timeout,
        )

    def require_status(self, name, response, expected):
        if response.status != expected:
            raise RuntimeError(f"{name}: expected {expected}, got {response.status}: {response.body}")

    def expect(self, name, response, expected):
        detail = f"HTTP {response.status}; expected {expected}"
        if response.status != expected:
            detail += f"; response={response.body}"
        self.check(name, response.status == expected, detail)

    def create_event(self, purpose):
        fixture = {
            "name": f"reservation-test-{purpose}-{uuid4().hex}",
            "venue": "Reservation test fixture",
            "startDate": utc_text(datetime.now(timezone.utc) + timedelta(days=2)),
        }
        response = self.event_request("POST", "/api/events/create", {
            **fixture, "ticket": {"ticketQuantity": 1, "price": 100},
        })
        self.require_status("Create test event", response, 201)
        # The current create endpoint returns no ID, so locate our unique name.
        response = self.event_request("GET", "/api/events")
        self.require_status("Find test event", response, 200)
        events = api_data(response)
        if not isinstance(events, list):
            raise RuntimeError(f"Unexpected event list: {response.body}")
        matches = [event for event in events if event.get("name") == fixture["name"]]
        if len(matches) != 1:
            raise RuntimeError("The newly created test event could not be uniquely located.")
        fixture["id"] = str(UUID(matches[0]["id"]))
        self.fixtures.append(fixture)
        print(f"Fixture | {fixture['name']} | eventId={fixture['id']}", flush=True)
        return fixture

    def update_event(self, fixture, status, start_date=None):
        payload = {key: fixture[key] for key in ("id", "name", "venue", "startDate")}
        payload["status"] = status  # EventStatus: Draft=0, Published=1, Cancelled=2.
        if start_date is not None:
            payload["startDate"] = start_date
        response = self.event_request("PUT", "/api/events/update", payload)
        self.require_status("Update test event", response, 200)

    def get_ticket(self, fixture):
        response = self.event_request("GET", f"/api/events/{fixture['id']}/tickets")
        self.require_status("List test tickets", response, 200)
        tickets = api_data(response)
        if not isinstance(tickets, list) or len(tickets) != 1:
            raise RuntimeError(f"Expected exactly one fixture ticket: {response.body}")
        ticket_id = str(UUID(tickets[0]["id"]))
        fixture["ticketId"] = ticket_id
        return ticket_id

    def database_state(self, ticket_id):
        ticket_id = str(UUID(ticket_id))
        sql = f"""
            SELECT json_build_object(
                'reservations', COALESCE((SELECT json_agg(json_build_object(
                    'id', "Id", 'userId', "UserId", 'status', "Status"))
                    FROM "Reservations" WHERE "TicketId" = '{ticket_id}'::uuid), '[]'::json),
                'inventories', COALESCE((SELECT json_agg(json_build_object(
                    'status', "Status", 'version', "Version"))
                    FROM "TicketInventories" WHERE "TicketId" = '{ticket_id}'::uuid), '[]'::json)
            );
        """
        completed = subprocess.run(
            [self.args.docker_command, "compose", "exec", "-T", "reservation-db",
             "psql", "-U", "reservationapp", "-d", "reservationdb",
             "-tA", "-v", "ON_ERROR_STOP=1", "-c", sql],
            cwd=PROJECT_ROOT, capture_output=True, text=True, timeout=30,
        )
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
                    and reservations[0]["id"] == winner["id"]
                    and reservations[0]["userId"] == winner["userId"]
                    and inventories[0]["status"] == 1
                    and inventories[0]["version"] == 1
                )
            self.check("PostgreSQL state", passed, f"ticket={ticket_id}; {state}")
        except (OSError, ValueError, RuntimeError, subprocess.TimeoutExpired) as error:
            self.check("PostgreSQL state", False, str(error))

    def run_race(self, round_number):
        fixture = self.create_event(f"race-{round_number}")
        self.update_event(fixture, 1)
        ticket_id = self.get_ticket(fixture)
        self.verify_ticket_contract(ticket_id, fixture["id"])
        participants = self.args.concurrency
        barrier = threading.Barrier(participants + 1)
        race_started = datetime.now(timezone.utc)

        def contender():
            user_id = str(uuid4())
            try:
                barrier.wait(timeout=max(30, self.args.timeout))
                response = self.reserve(ticket_id, user_id)
            except threading.BrokenBarrierError:
                response = Response(None, "Start barrier timed out", 0, time.perf_counter())
            return user_id, response

        with ThreadPoolExecutor(max_workers=participants) as executor:
            futures = [executor.submit(contender) for _ in range(participants)]
            try:
                barrier.wait(timeout=max(30, self.args.timeout))
            except threading.BrokenBarrierError:
                barrier.abort()
            outcomes = [future.result() for future in futures]

        statuses = Counter(response.status for _, response in outcomes)
        passed = statuses == Counter({201: 1, 409: participants - 1})
        start_times = [response.started_at for _, response in outcomes]
        start_spread_ms = (max(start_times) - min(start_times)) * 1000
        detail = f"{dict(statuses)}; client start spread={start_spread_ms:.1f}ms"
        self.check(f"Race round {round_number} ({participants} requests)", passed, detail)
        failures = [asdict(response) for _, response in outcomes if response.status not in (201, 409)]
        for response in failures[:3]:
            print(f"Unexpected response | {response}", flush=True)
        self.races.append({
            "ticketId": ticket_id, "statuses": {str(k): v for k, v in statuses.items()},
            "startSpreadMs": start_spread_ms,
            "maxLatencyMs": max(response.elapsed_ms for _, response in outcomes),
            "unexpectedResponses": failures,
        })
        winners = [(user, response) for user, response in outcomes if response.status == 201]
        if len(winners) == 1:
            user_id, response = winners[0]
            winner = api_data(response)
            valid = False
            try:
                expires = datetime.fromisoformat(winner["expiresAt"].replace("Z", "+00:00"))
                ttl_seconds = (expires - race_started).total_seconds()
                valid = (
                    UUID(winner["id"]).int != 0
                    and winner["ticketId"] == ticket_id
                    and winner["userId"] == user_id
                    and winner["status"] == "Pending"
                    and 590 <= ttl_seconds <= 600 + self.args.timeout + start_spread_ms / 1000
                )
            except (KeyError, TypeError, ValueError, AttributeError):
                pass
            self.check("Successful reservation payload and TTL", valid, str(winner))
            self.expect("Same user repeats request", self.reserve(ticket_id, user_id), 409)
            self.expect("Another user requests reserved ticket", self.reserve(ticket_id), 409)
            if valid:
                self.verify_database(ticket_id, winner)
            elif self.args.verify_db:
                self.check("PostgreSQL state", False, "Success payload invalid; cannot match winner.")
        elif self.args.verify_db:
            self.check("PostgreSQL state", False, "Cannot match a unique successful response.")

    def verify_ticket_contract(self, ticket_id, event_id):
        if not self.args.internal_event_url:
            if "Internal EventService contract" not in self.skipped_checks:
                self.skipped_checks.append("Internal EventService contract")
                print("SKIP | Internal EventService contract. Supply --internal-event-url "
                      "with a directly reachable EventService address to check it.", flush=True)
            return
        contract = request(
            "GET", self.args.internal_event_url + f"/internal/tickets/{ticket_id}",
            timeout=self.args.timeout,
        )
        compatible = (
            contract.status == 200 and isinstance(contract.body, dict)
            and contract.body.get("ticketId") == ticket_id
            and contract.body.get("eventId") == event_id
            and contract.body.get("canReserve") is True
        )
        self.check(
            "EventService response matches ReservationService client",
            compatible,
            "Client expects ticketId/eventId/canReserve at JSON root; "
            f"HTTP {contract.status}, response={contract.body}",
        )

    def run_business_rules(self):
        unknown_ticket = str(uuid4())
        self.expect("Unknown ticket", self.reserve(unknown_ticket), 404)
        self.expect("Empty ticket ID", self.reserve(EMPTY_ID), 422)
        self.expect("Empty user ID", self.reserve(unknown_ticket, EMPTY_ID), 422)
        self.expect("Malformed ticket GUID", self.reserve("not-a-guid"), 400)
        self.expect("Malformed user GUID", self.reserve(unknown_ticket, "not-a-guid"), 400)
        self.verify_database(unknown_ticket)

        fixture = self.create_event("rules")
        self.expect("Draft event ticket list", self.event_request(
            "GET", f"/api/events/{fixture['id']}/tickets"), 422)
        self.update_event(fixture, 1)
        ticket_id = self.get_ticket(fixture)
        self.update_event(fixture, 0)
        self.expect("Draft event reservation", self.reserve(ticket_id), 422)
        self.update_event(fixture, 2)
        self.expect("Cancelled event reservation", self.reserve(ticket_id), 422)
        self.update_event(fixture, 1, utc_text(datetime.now(timezone.utc) - timedelta(days=1)))
        self.expect("Started event reservation", self.reserve(ticket_id), 422)
        self.update_event(fixture, 1)
        self.require_status("Delete own rules fixture", self.event_request(
            "DELETE", f"/api/events/delete/{fixture['id']}"), 200)
        self.expect("Deleted event reservation", self.reserve(ticket_id), 404)
        self.expect("Deleted event ticket list", self.event_request(
            "GET", f"/api/events/{fixture['id']}/tickets"), 404)
        self.verify_database(ticket_id)

    def run(self):
        print(f"Targets | mode={self.args.mode}; EventService={self.args.event_url}; "
              f"ReservationService={self.args.reservation_url}", flush=True)
        for name, url, gateway_path in (
                ("EventService", self.args.event_url, "/health/events"),
                ("ReservationService", self.args.reservation_url, "/health/reservations")):
            path = gateway_path if self.args.mode == "gateway" else "/health"
            self.require_status(f"{name} health", request(
                "GET", url + path, timeout=self.args.timeout), 200)
        self.verify_event_api()
        if self.args.mode == "gateway":
            response = self.event_request("GET", f"/internal/tickets/{uuid4()}")
            self.require_status("Gateway must block internal endpoints", response, 403)
            self.check("Gateway blocks internal endpoints", True, "HTTP 403")
        for round_number in range(1, self.args.rounds + 1):
            self.run_race(round_number)
        self.run_business_rules()

    def verify_event_api(self):
        url = self.args.event_url + "/api/events"
        response = self.event_request("GET", "/api/events")
        if response.status != 200 or not isinstance(api_data(response), list):
            raise RuntimeError(
                f"EventService API was not found at {url} (HTTP {response.status}). "
                "Expected a JSON event list. Check --event-url and the container port; "
                "this address may belong to a different application. "
                "Docker Compose gateway: http://localhost:8080; "
                "dotnet run: use --mode direct with the service URLs."
            )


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


def parse_arguments(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mode", choices=("gateway", "direct"), default="gateway",
                        help="Gateway uses service-specific health routes; direct uses /health.")
    parser.add_argument("--event-url", type=base_url, help="Event API base URL.")
    parser.add_argument("--reservation-url", type=base_url, help="Reservation API base URL.")
    parser.add_argument("--internal-event-url", type=base_url,
                        help="Optional directly reachable EventService URL for contract checks.")
    parser.add_argument("--concurrency", type=positive_number, default=50)
    parser.add_argument("--rounds", type=positive_number, default=1)
    parser.add_argument("--timeout", type=positive_number, default=15)
    parser.add_argument("--verify-db", action="store_true", help="Read PostgreSQL via Docker Compose psql.")
    parser.add_argument("--docker-command", default="docker", help="Docker executable name or full path.")
    parser.add_argument("--report", type=Path, help="Optional JSON report destination.")
    args = parser.parse_args(argv)
    if args.concurrency < 2 or args.concurrency > 500:
        parser.error("--concurrency must be between 2 and 500.")
    if args.rounds > 100:
        parser.error("--rounds must not exceed 100.")
    args.event_url = args.event_url or (
        "http://localhost:8080" if args.mode == "gateway" else "http://localhost:5274")
    args.reservation_url = args.reservation_url or (
        "http://localhost:8080" if args.mode == "gateway" else "http://localhost:5107")
    if args.mode == "direct" and not args.internal_event_url:
        args.internal_event_url = args.event_url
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
    failures = sum(not check["passed"] for check in runner.checks)
    print(f"\nResult: {'ERROR (test not completed)' if setup_error else ('FAIL' if failures else 'PASS')}")
    print(f"Checks: {len(runner.checks)}; failed: {failures}; setup error: {bool(setup_error)}")
    if not args.verify_db:
        print("SKIP | PostgreSQL checks. HTTP results alone do not prove database consistency.")
    if runner.fixtures:
        print("Fixtures remain for inspection; only the rules fixture is soft-deleted.")
    else:
        print("No fixtures were created.")
    print("Expiry, payments, authentication and idempotent replay are not covered by this suite.")
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps({
            "checks": runner.checks, "fixtures": runner.fixtures, "races": runner.races,
            "skippedChecks": runner.skipped_checks,
            "targets": {"mode": args.mode, "eventUrl": args.event_url,
                        "reservationUrl": args.reservation_url,
                        "internalEventUrl": args.internal_event_url},
            "databaseVerified": args.verify_db and setup_error is None and failures == 0,
            "setupError": setup_error,
        }, ensure_ascii=False, indent=2), encoding="utf-8")
        print(f"Report | {args.report.resolve()}")
    return 2 if setup_error else (1 if failures else 0)


if __name__ == "__main__":
    sys.exit(main())
