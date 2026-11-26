import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, ApiError } from "../api/client";
import { ErrorState, Loading } from "../components/Status";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";

// The simulated provider turns these test cards into tokens. Nothing else leaves the browser.
const testCards = [
  { number: "4242 4242 4242 4242", token: "tok_success", label: "Başarılı ödeme" },
  { number: "4000 0000 0000 0002", token: "tok_declined", label: "Kart reddedilir" },
  { number: "4000 0000 0000 9995", token: "tok_insufficient", label: "Limit yetersiz" },
  { number: "4000 0000 0000 0044", token: "tok_timeout", label: "Zaman aşımı" },
];

function newKey() {
  // randomUUID needs a secure context; plain http on a LAN address is not one.
  return typeof crypto.randomUUID === "function"
    ? crypto.randomUUID()
    : Array.from(crypto.getRandomValues(new Uint8Array(16)), (b) => b.toString(16).padStart(2, "0")).join("");
}

function useCountdown(until: string | undefined) {
  const [now, setNow] = useState(Date.now());

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 500);
    return () => window.clearInterval(timer);
  }, []);

  return until ? Math.max(0, Math.ceil((new Date(until).getTime() - now) / 1000)) : 0;
}

export function CheckoutPage() {
  const { holdId = "" } = useParams();
  const navigate = useNavigate();
  const page = useAsync(
    async (signal) => {
      const hold = await api.hold(holdId, signal);
      return { hold, showtime: await api.showtime(hold.eventId, signal) };
    },
    [holdId],
  );

  const [card, setCard] = useState("");
  const [busy, setBusy] = useState(false);
  const [message, setMessage] = useState<string>();
  // One key per payment attempt: a double click or a network retry cannot create two orders.
  const attempt = useRef<{ token: string; key: string }>(undefined);
  const remaining = useCountdown(page.data?.hold.expiresAt);

  // If payment already started (for example after a reload), go and watch that order.
  const existingOrder = page.data?.hold.orderId;
  useEffect(() => {
    if (existingOrder) navigate(`/siparis/${existingOrder}`, { replace: true });
  }, [existingOrder, navigate]);

  if (page.loading) return <Loading />;
  if (page.error || !page.data) return <ErrorState error={page.error!} onRetry={page.reload} />;

  const { hold, showtime } = page.data;
  const ids = new Set(hold.items.map((item) => item.ticketId));
  const seats = showtime.seats.filter((seat) => ids.has(seat.ticketId));
  const total = seats.reduce((sum, seat) => sum + seat.price, 0);
  const expired = hold.status !== "Pending" || remaining === 0;

  async function pay(event: FormEvent) {
    event.preventDefault();
    const digits = card.replace(/\D/g, "");
    const match = testCards.find((x) => x.number.replace(/\s/g, "") === digits);

    if (!match) {
      setMessage("Bu gösterimde yalnızca aşağıdaki test kartları kullanılabilir.");
      return;
    }

    if (attempt.current?.token !== match.token) attempt.current = { token: match.token, key: newKey() };

    setBusy(true);
    setMessage(undefined);
    try {
      const order = await api.createOrder(holdId, match.token, attempt.current.key);
      navigate(`/siparis/${order.id}`);
    } catch (error) {
      // After a rejected request the next try is a new attempt. After a lost connection it is
      // the same one, so the key is kept.
      if (error instanceof ApiError && error.status >= 400 && error.status < 500) attempt.current = undefined;
      setMessage((error as Error).message);
      setBusy(false);
    }
  }

  async function cancel() {
    setBusy(true);
    try {
      await api.cancelHold(holdId);
      navigate(`/seans/${hold.eventId}`);
    } catch (error) {
      setMessage((error as Error).message);
      setBusy(false);
    }
  }

  if (expired) {
    return (
      <div className="state">
        <h1>Süre doldu</h1>
        <p>Koltuklar tekrar satışa açıldı.</p>
        <Link to={`/seans/${hold.eventId}`} className="button">Yeniden seç</Link>
      </div>
    );
  }

  const minutes = Math.floor(remaining / 60);
  const seconds = String(remaining % 60).padStart(2, "0");

  return (
    <div className="container booking">
      <section>
        <h1>Ödeme</h1>
        <p className="timer" data-urgent={remaining < 60}>
          Koltuklarınız <strong>{minutes}:{seconds}</strong> boyunca sizin için ayrıldı.
        </p>

        <form className="panel" onSubmit={pay}>
          <label className="field">
            Kart numarası
            <input
              inputMode="numeric"
              autoComplete="off"
              placeholder="4242 4242 4242 4242"
              maxLength={19}
              value={card}
              onChange={(event) =>
                setCard(event.target.value.replace(/\D/g, "").slice(0, 16).replace(/(.{4})(?=.)/g, "$1 "))
              }
              required
            />
          </label>
          <p className="muted">Gerçek kart bilgisi girmeyin. Bir test kartı seçin:</p>
          <div className="test-cards">
            {testCards.map((x) => (
              <button type="button" key={x.token} className="test-card" aria-pressed={card === x.number} onClick={() => setCard(x.number)}>
                <strong>{x.label}</strong>
                <span>•••• {x.number.slice(-4)}</span>
              </button>
            ))}
          </div>
          {message && <p className="alert" role="alert">{message}</p>}
          <button className="button button--wide" disabled={busy}>
            {busy ? "Gönderiliyor…" : `${formatMoney(total)} öde`}
          </button>
        </form>
      </section>

      <aside className="summary">
        <h2>{showtime.movie.title}</h2>
        <p className="muted">{formatDate(showtime.startsAt)}<br />{formatTime(showtime.startsAt)} · {showtime.hall.name}</p>
        <ul className="lines">
          {seats.map((seat) => (
            <li key={seat.ticketId}>
              <span>Koltuk {seat.label}</span>
              <strong>{formatMoney(seat.price)}</strong>
            </li>
          ))}
        </ul>
        <div className="total"><span>Toplam</span><strong>{formatMoney(total)}</strong></div>
        <button className="button button--ghost button--wide" onClick={cancel} disabled={busy}>Vazgeç ve koltukları bırak</button>
      </aside>
    </div>
  );
}
