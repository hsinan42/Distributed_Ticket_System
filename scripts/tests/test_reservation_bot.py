"""Checks that the test bot detects failures instead of reporting false success."""

from contextlib import redirect_stdout
from datetime import datetime, timedelta, timezone
import importlib.util
import io
import json
from pathlib import Path
import sys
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


class ReservationBotTests(unittest.TestCase):
    def runner(self, mode="correct", verify_db=False):
        arguments = ["--mode", "direct", "--concurrency", "8", "--timeout", "5"]
        if verify_db:
            arguments.append("--verify-db")
        runner = bot.ReservationTests(bot.parse_arguments(arguments))
        ticket_id, event_id = str(uuid4()), str(uuid4())
        fixture = {"id": event_id, "ticketId": ticket_id}
        runner.create_event = lambda _: fixture
        runner.update_event = lambda *args: None
        runner.get_ticket = lambda _: ticket_id
        runner.event_request = lambda *args: bot.Response(200, {
            "ticketId": ticket_id, "eventId": event_id, "canReserve": True,
        }, 0, 0)
        entered = threading.Barrier(8)
        lock = threading.Lock()
        calls = 0

        def reserve(ticket, user=None):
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
                    "id": str(uuid4()), "ticketId": ticket, "userId": user,
                    "expiresAt": bot.utc_text(datetime.now(timezone.utc) + timedelta(minutes=10)),
                    "status": "Pending",
                }
                if mode == "bad-payload":
                    body.pop("id")
                return bot.Response(201, body, 1, call)
            return bot.Response(409, {"detail": "Already reserved"}, 1, call)

        runner.reserve = reserve
        return runner

    def run_race(self, runner):
        with redirect_stdout(io.StringIO()), patch.object(
                bot, "request", side_effect=lambda *args, **kwargs: runner.event_request()):
            runner.run_race(1)

    def test_gateway_defaults_do_not_call_internal_service_directly(self):
        args = bot.parse_arguments([])
        self.assertEqual(args.mode, "gateway")
        self.assertEqual(args.event_url, "http://localhost:8080")
        self.assertEqual(args.reservation_url, "http://localhost:8080")
        self.assertIsNone(args.internal_event_url)

    def test_direct_mode_defaults_preserve_local_service_contract_check(self):
        args = bot.parse_arguments(["--mode", "direct"])
        self.assertEqual(args.event_url, "http://localhost:5274")
        self.assertEqual(args.reservation_url, "http://localhost:5107")
        self.assertEqual(args.internal_event_url, args.event_url)

    def test_gateway_checks_each_service_health_and_blocks_internal_route(self):
        runner = bot.ReservationTests(bot.parse_arguments([]))
        with redirect_stdout(io.StringIO()), \
                patch.object(bot, "request", side_effect=[
                    bot.Response(200, "Healthy", 0, 0),
                    bot.Response(200, "Healthy", 0, 0),
                    bot.Response(200, {"data": []}, 0, 0),
                    bot.Response(403, None, 0, 0),
                ]) as request, patch.object(runner, "run_race") as race, \
                patch.object(runner, "run_business_rules"):
            runner.run()
        urls = [call.args[1] for call in request.call_args_list]
        self.assertEqual(urls[:3], [
            "http://localhost:8080/health/events",
            "http://localhost:8080/health/reservations",
            "http://localhost:8080/api/events",
        ])
        self.assertTrue(urls[3].startswith("http://localhost:8080/internal/tickets/"))
        race.assert_called_once_with(1)

    def test_unhealthy_backend_stops_before_creating_fixtures(self):
        runner = bot.ReservationTests(bot.parse_arguments([]))
        with redirect_stdout(io.StringIO()), patch.object(
                bot, "request", return_value=bot.Response(502, None, 0, 0)), \
                patch.object(runner, "run_race") as race:
            with self.assertRaisesRegex(RuntimeError, "EventService health"):
                runner.run()
            race.assert_not_called()

    def test_gateway_exposing_internal_route_stops_before_race(self):
        runner = bot.ReservationTests(bot.parse_arguments([]))
        with redirect_stdout(io.StringIO()), patch.object(bot, "request", side_effect=[
                bot.Response(200, "Healthy", 0, 0),
                bot.Response(200, "Healthy", 0, 0),
                bot.Response(200, [], 0, 0),
                bot.Response(404, None, 0, 0),
        ]), patch.object(runner, "run_race") as race:
            with self.assertRaisesRegex(RuntimeError, "Gateway must block internal endpoints"):
                runner.run()
            race.assert_not_called()

    def test_gateway_race_skips_unreachable_contract_without_failing(self):
        runner = self.runner()
        runner.args.mode = "gateway"
        runner.args.internal_event_url = None
        self.run_race(runner)
        self.assertTrue(all(check["passed"] for check in runner.checks))
        self.assertEqual(runner.skipped_checks, ["Internal EventService contract"])
        self.assertEqual(runner.races[0]["statuses"], {"201": 1, "409": 7})

    def test_internal_contract_uses_separate_url(self):
        runner = bot.ReservationTests(bot.parse_arguments([
            "--internal-event-url", "http://localhost:5274/",
        ]))
        ticket_id, event_id = str(uuid4()), str(uuid4())
        with redirect_stdout(io.StringIO()), patch.object(bot, "request", return_value=bot.Response(
                200, {"ticketId": ticket_id, "eventId": event_id, "canReserve": True}, 0, 0)) as request:
            runner.verify_ticket_contract(ticket_id, event_id)
        request.assert_called_once_with(
            "GET", f"http://localhost:5274/internal/tickets/{ticket_id}", timeout=15)
        self.assertTrue(runner.checks[0]["passed"])

    def test_correct_race_and_repeat_requests_pass(self):
        runner = self.runner()
        self.run_race(runner)
        self.assertTrue(all(check["passed"] for check in runner.checks))
        self.assertEqual(runner.races[0]["statuses"], {"201": 1, "409": 7})

    def test_multiple_winners_fail(self):
        runner = self.runner("oversell")
        self.run_race(runner)
        self.assertFalse(next(check for check in runner.checks if check["name"].startswith("Race"))["passed"])

    def test_dependency_failure_does_not_pass_as_conflict(self):
        runner = self.runner("unavailable")
        self.run_race(runner)
        self.assertEqual(runner.races[0]["statuses"], {"503": 8})
        self.assertTrue(any(not check["passed"] for check in runner.checks))

    def test_invalid_success_payload_fails_without_crashing(self):
        runner = self.runner("bad-payload")
        self.run_race(runner)
        check = next(check for check in runner.checks if "payload" in check["name"])
        self.assertFalse(check["passed"])

    def test_wrapped_catalog_response_fails_contract_check(self):
        runner = self.runner()
        original = runner.event_request
        runner.event_request = lambda *args: bot.Response(200, {"data": original().body}, 0, 0)
        self.run_race(runner)
        self.assertFalse(runner.checks[0]["passed"])

    def test_missing_event_id_fails_contract_check(self):
        runner = self.runner()
        original = runner.event_request
        runner.event_request = lambda *args: bot.Response(200, {
            **original().body, "eventId": None,
        }, 0, 0)
        self.run_race(runner)
        self.assertFalse(runner.checks[0]["passed"])

    def test_database_duplicate_rows_fail(self):
        runner = self.runner(verify_db=True)
        winner = {"id": str(uuid4()), "userId": str(uuid4())}
        row = {**winner, "status": 0}
        runner.database_state = lambda _: {
            "reservations": [row, row], "inventories": [{"status": 1, "version": 1}],
        }
        with redirect_stdout(io.StringIO()):
            runner.verify_database(str(uuid4()), winner)
        self.assertFalse(runner.checks[-1]["passed"])

    def test_http_business_error_body_is_retained(self):
        body = json.dumps({"detail": "Already reserved"}).encode()
        error = HTTPError("http://localhost", 409, "Conflict", {}, io.BytesIO(body))
        with patch.object(bot, "build_opener") as opener:
            opener.return_value.open.side_effect = error
            response = bot.request("POST", "http://localhost", {})
        self.assertEqual(response.status, 409)
        self.assertEqual(response.body["detail"], "Already reserved")

    def test_transport_timeout_is_not_an_http_success(self):
        with patch.object(bot, "build_opener") as opener:
            opener.return_value.open.side_effect = TimeoutError("Timed out")
            response = bot.request("POST", "http://localhost", {})
        self.assertIsNone(response.status)
        self.assertIn("Timed out", response.body)

    def test_html_app_with_healthy_status_stops_before_race(self):
        runner = self.runner()
        runner.event_request = lambda *args: bot.Response(200, "<!DOCTYPE html><html>Expo</html>", 0, 0)
        with patch.object(bot, "request", return_value=bot.Response(200, "Healthy", 0, 0)), \
                patch.object(runner, "run_race") as race:
            with self.assertRaisesRegex(RuntimeError, "Check --event-url"):
                runner.run()
            race.assert_not_called()

    def test_missing_event_api_stops_before_race(self):
        runner = self.runner()
        runner.event_request = lambda *args: bot.Response(404, None, 0, 0)
        with patch.object(bot, "request", return_value=bot.Response(200, "Healthy", 0, 0)), \
                patch.object(runner, "run_race") as race:
            with self.assertRaisesRegex(RuntimeError, "HTTP 404"):
                runner.run()
            race.assert_not_called()


if __name__ == "__main__":
    unittest.main()
