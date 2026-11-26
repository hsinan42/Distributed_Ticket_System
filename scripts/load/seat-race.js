// Load test: many users compete for few seats. See docs/testing.md for how to run it.
import http from "k6/http";
import crypto from "k6/crypto";
import encoding from "k6/encoding";
import { check, fail } from "k6";
import { Counter } from "k6/metrics";

const base = __ENV.BASE_URL || "http://nginx";
const users = Number(__ENV.USERS || 500);
const seats = Number(__ENV.SEATS || 1);
const signingKey = __ENV.JWT_SIGNING_KEY;

const created = new Counter("holds_created");
const rejected = new Counter("holds_rejected");
const unexpected = new Counter("holds_unexpected");

export const options = {
  scenarios: {
    race: { executor: "per-vu-iterations", vus: users, iterations: 1, maxDuration: "2m" },
  },
  thresholds: {
    // Never more winners than seats, and no errors of any other kind.
    holds_created: [`count>0`, `count<=${seats}`],
    holds_unexpected: ["count==0"],
    checks: ["rate==1"],
  },
};

function uuid() {
  return "10000000-1000-4000-8000-100000000000".replace(/[018]/g, (c) =>
    (Number(c) ^ ((Math.random() * 16) >> (Number(c) / 4))).toString(16));
}

// A development token signed with the local key, so no accounts need to be registered.
function token() {
  const now = Math.floor(Date.now() / 1000);
  const part = (value) => encoding.b64encode(JSON.stringify(value), "rawurl");
  const body = `${part({ alg: "HS256", typ: "JWT" })}.${part({
    iss: "ticketing-identity", aud: "ticketing", sub: uuid(), name: "load test",
    role: "customer", iat: now, nbf: now, exp: now + 3600,
  })}`;
  return `${body}.${crypto.hmac("sha256", signingKey, body, "base64rawurl")}`;
}

const json = (bearer) => ({
  headers: { "Content-Type": "application/json", Authorization: `Bearer ${bearer}` },
});

export function setup() {
  if (!signingKey) fail("JWT_SIGNING_KEY is required.");

  const login = http.post(`${base}/api/auth/login`, JSON.stringify({
    email: __ENV.ADMIN_EMAIL || "admin@example.com", password: __ENV.ADMIN_PASSWORD,
  }), { headers: { "Content-Type": "application/json" } });
  if (login.status !== 200) fail(`Admin login failed: ${login.status}`);
  const admin = login.json("token");

  const event = {
    name: `load-test-${uuid()}`, venue: "Load test",
    startDate: new Date(Date.now() + 172800000).toISOString(),
  };
  const response = http.post(`${base}/api/events/create`,
    JSON.stringify({ ...event, ticket: { ticketQuantity: seats, price: 100 } }), json(admin));
  if (response.status !== 201) fail(`Event creation failed: ${response.status}`);
  const id = response.json("data.id");
  http.put(`${base}/api/events/update`, JSON.stringify({ ...event, id, status: 1 }), json(admin));

  const tickets = http.get(`${base}/api/events/${id}/tickets`).json("data").map((x) => x.id);
  return { admin, id, tickets };
}

export default function (data) {
  const seat = data.tickets[Math.floor(Math.random() * data.tickets.length)];
  const response = http.post(`${base}/api/reservations`,
    JSON.stringify({ ticketIds: [seat] }), {
      ...json(token()),
      responseCallback: http.expectedStatuses(201, 409),
    });

  if (response.status === 201) created.add(1);
  else if (response.status === 409) rejected.add(1);
  else unexpected.add(1);
}

export function teardown(data) {
  const taken = http.get(`${base}/api/reservations/events/${data.id}/seats`).json();
  const unique = new Set(taken.map((x) => x.ticketId));
  console.log(`Seats held: ${taken.length} of ${data.tickets.length}`);
  check(taken, {
    "no seat is held twice": () => unique.size === taken.length,
    "held seats never exceed the capacity": () => taken.length <= data.tickets.length,
  });
  http.del(`${base}/api/events/delete/${data.id}`, null, json(data.admin));
}
