"""Checks that the test bot detects failures instead of reporting false success."""

from contextlib import redirect_stdout
from datetime import datetime, timedelta, timezone
import base64
import importlib.util
import io
import json
from pathlib import Path
import sys
import tempfile
import threading
import unittest
from unittest.mock import patch
from urllib.error import HTTPError
from uuid import uuid4


SCRIPT = Path(__file__).resolve().parents[1] / "test_reservations.py"
SPEC = importlib.util.spec_from_file_location("reservation_bot", SCRIPT)
bot = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = bot
SPEC.loader.exec_module(bot)

ENV = {"JWT_SIGNING_KEY": "k" * 64, "ADMIN_PASSWORD": "unit-test-only"}


def claims_of(token):
    payload = token.split(".")[1]
    return json.loads(base64.urlsafe_b64decode(payload + "=" * (-len(payload) % 4)))


def arguments(*extra):
    with patch.dict(bot.os.environ, ENV):
        return bot.parse_arguments(["--env-file", "does-not-exist", *extra])


class ReservationBotTests(unittest.TestCase):
    def runner(self, mode="correct", verify_db=False):
        extra = ["--concurrency", "8", "--timeout", "5"]
        if verify_db:
            extra.append("--verify-db")
        runner = bot.ReservationTests(arguments(*extra))
        ticket_id, event_id = str(uuid4()), str(uuid4())
        runner.published_event = lambda *args, **kwargs: ({"id": event_id}, [ticket_id])
        entered = threading.Barrier(8)
        lock = threading.Lock()
        calls = 0

        def reserve(ticket_ids, token=None):
            nonlocal calls
            if threading.current_thread() is not threading.main_thread():
                entered.wait(timeout=5)
            with lock:
                calls += 1
                call = calls
            if mode == "unavailable":
                return bot.Response(503, {"detail": "EventService unavailable"}, 1, call)
            if mode == "oversell" or call == 1:
                body = {
                    "holdId": str(uuid4()), "eventId": event_id,
                    "userId": claims_of(token or runner.customer())["sub"],
                    "expiresAt": bot.utc_text(datetime.now(timezone.utc) + timedelta(minutes=10)),
                    "status": "Pending",
                    "items": [{"reservationId": str(uuid4()), "ticketId": ticket_ids[0]}],
                }
                if mode == "bad-payload":
                    body.pop("holdId")
                return bot.Response(201, body, 1, call)
            return bot.Response(409, {"detail": "Already reserved"}, 1, call)

        runner.reserve = reserve
        return runner

    def run_race(self, runner):
        with redirect_stdout(io.StringIO()):
            runner.run_race(1)
        return runner.checks

    def test_correct_race_passes(self):
        checks = self.run_race(self.runner())

        self.assertTrue(checks)
        self.assertTrue(all(check["passed"] for check in checks), checks)

    def test_oversell_is_reported(self):
        checks = self.run_race(self.runner("oversell"))

        self.assertFalse(checks[0]["passed"])

    def test_unavailable_service_is_not_a_pass(self):
        checks = self.run_race(self.runner("unavailable"))

        self.assertFalse(checks[0]["passed"])

    def test_incomplete_success_payload_fails(self):
        checks = self.run_race(self.runner("bad-payload"))

        payload = [c for c in checks if c["name"] == "Winning hold payload and lifetime"]
        self.assertEqual([False], [c["passed"] for c in payload])

    def test_database_mismatch_is_reported(self):
        runner = self.runner(verify_db=True)
        runner.database_state = lambda _: {"reservations": [], "inventories": []}

        checks = self.run_race(runner)

        database = [c for c in checks if c["name"] == "PostgreSQL state"]
        self.assertEqual([False], [c["passed"] for c in database])

    def test_each_contender_is_a_different_user(self):
        users = {claims_of(bot.mint_token("k" * 64))["sub"] for _ in range(20)}

        self.assertEqual(20, len(users))

    def test_http_errors_keep_status_and_body(self):
        error = HTTPError("http://x", 409, "Conflict", {}, io.BytesIO(b'{"detail":"taken"}'))
        with patch.object(bot, "open_url", side_effect=error):
            response = bot.request("GET", "http://x")

        self.assertEqual((409, {"detail": "taken"}), (response.status, response.body))

    def test_connection_failure_has_no_status(self):
        with patch.object(bot, "open_url", side_effect=OSError("refused")):
            self.assertIsNone(bot.request("GET", "http://x").status)


class ArgumentTests(unittest.TestCase):
    def test_gateway_port_comes_from_the_env_file(self):
        with tempfile.TemporaryDirectory() as folder:
            env_file = Path(folder) / ".env"
            env_file.write_text("# comment\nGATEWAY_PORT=8123\n", encoding="utf-8")
            clean = {k: v for k, v in bot.os.environ.items() if k != "GATEWAY_PORT"}
            with patch.dict(bot.os.environ, {**clean, **ENV}, clear=True):
                args = bot.parse_arguments(["--env-file", str(env_file)])

        self.assertEqual("http://localhost:8123", args.url)

    def test_missing_secrets_stop_the_run(self):
        with patch.dict(bot.os.environ, {}, clear=True), redirect_stdout(io.StringIO()), \
                patch("sys.stderr", new_callable=io.StringIO), self.assertRaises(SystemExit):
            bot.parse_arguments(["--env-file", "does-not-exist"])


if __name__ == "__main__":
    unittest.main()
