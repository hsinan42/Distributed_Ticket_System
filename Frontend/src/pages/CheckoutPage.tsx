import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, ApiError } from "../api/client";
import { BookingMovie, BookingSteps } from "../components/BookingSummary";
import { Icon } from "../components/Icon";
import { ErrorState, Loading } from "../components/Status";
import { formatMoney } from "../lib/format";
import { useAsync } from "../lib/useAsync";
import { formatCountdown, useCountdown } from "../lib/useCountdown";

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

export function CheckoutPage() {
  const { holdId = "" } = useParams();
  return <Checkout key={holdId} holdId={holdId} />;
}

function Checkout({ holdId }: { holdId: string }) {
  const navigate = useNavigate();
  const page = useAsync(
    async (signal) => {
      const hold = await api.hold(holdId, signal);
      if (hold.orderId || hold.status !== "Pending") return { hold };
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
  if (existingOrder) return <Loading label="Siparişiniz açılıyor…" />;

  const { hold, showtime } = page.data;
  const expired = hold.status !== "Pending" || remaining === 0;
  const ids = new Set(hold.items.map((item) => item.ticketId));
  const seats = showtime?.seats.filter((seat) => ids.has(seat.ticketId)) ?? [];
  const total = seats.reduce((sum, seat) => sum + seat.price, 0);

  async function pay(event: FormEvent) {
    event.preventDefault();
    if (busy || expired) return;
    const digits = card.replace(/\D/g, "");
    const match = testCards.find((x) => x.number.replace(/\s/g, "") === digits);

    if (!match) {
      setMessage("Demo ödeme seçeneklerinden birini seçin veya bir test kartı numarası girin.");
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
    if (busy) return;
    setBusy(true);
    try {
      await api.cancelHold(holdId);
      navigate(`/seans/${hold.eventId}`);
    } catch (error) {
      setMessage((error as Error).message);
      setBusy(false);
    }
  }

  if (expired || !showtime) {
    return (
      <div className="state state--panel">
        <div className="mark mark--fail"><Icon name="clock" /></div>
        <h1>{hold.status === "Cancelled" ? "Ayırma iptal edildi" : "Süre doldu"}</h1>
        <p>Koltukları yeniden seçerek devam edebilirsiniz.</p>
        <Link to={`/seans/${hold.eventId}`} className="button">Yeniden seç</Link>
      </div>
    );
  }

  if (!showtime.canReserve) {
    return (
      <div className="state state--panel">
        <h1>Seans satışa kapalı</h1>
        {message && <p className="alert" role="alert">{message}</p>}
        <button type="button" className="button" disabled={busy} onClick={cancel}>Koltukları bırak</button>
        <Link to={`/film/${showtime.movie.id}`} className="button button--ghost">Diğer seanslara bak</Link>
      </div>
    );
  }

  return (
    <div className="container booking checkout">
      <header className="checkout__head">
        <BookingSteps current="Demo ödeme" />
        <h1>Ödeme ve onay</h1>
        <p className="timer" data-urgent={remaining < 60}>
          <Icon name="clock" /> Kalan ayırma süresi <strong aria-label={`${formatCountdown(remaining)} dakika:saniye`}>{formatCountdown(remaining)}</strong>
        </p>
      </header>
      <aside className="summary checkout__summary" aria-label="Sipariş özeti">
        <BookingMovie movie={showtime.movie} hallName={showtime.hall.name} hallFormat={showtime.hall.format} startsAt={showtime.startsAt} />
        <ul className="lines">
          {seats.map((seat) => (
            <li key={seat.ticketId}><span>Koltuk {seat.label}</span><strong>{formatMoney(seat.price)}</strong></li>
          ))}
        </ul>
        <div className="total"><span>Toplam tutar</span><strong>{formatMoney(total)}</strong></div>
      </aside>

      <section className="checkout__form">
        <div className="section-head"><h2>Demo ödeme</h2><span className="badge">Simülasyon</span></div>
        <p className="muted">Gerçek kart bilgisi girmeyin. Ödeme sonucunu denemek için bir test kartı seçin.</p>
        <form onSubmit={pay}>
          <div className="test-cards" role="group" aria-label="Test kartları">
            {testCards.map((x) => (
              <button type="button" key={x.token} className="test-card" disabled={busy} aria-pressed={card === x.number} onClick={() => setCard(x.number)}>
                <span><strong>{x.label}</strong><small>•••• {x.number.slice(-4)}</small></span>
                <Icon name={card === x.number ? "check" : "card"} />
              </button>
            ))}
          </div>
          <div className="demo-card" aria-hidden="true">
            <span>Nocturne</span><Icon name="card" />
            <strong>{card.length > 4 ? `${card.slice(0, 4)} •••• •••• ${card.length === 19 ? card.slice(-4) : "••••"}` : "•••• •••• •••• ••••"}</strong>
          </div>
          <label className="field">
            Test kartı numarası
            <input
              inputMode="numeric"
              autoComplete="off"
              placeholder="4242 4242 4242 4242"
              maxLength={19}
              disabled={busy}
              value={card}
              onChange={(event) =>
                setCard(event.target.value.replace(/\D/g, "").slice(0, 16).replace(/(.{4})(?=.)/g, "$1 "))
              }
              required
            />
          </label>
          {message && <p className="alert" role="alert">{message}</p>}
          <button className="button button--wide" disabled={busy}>
            {busy ? "Gönderiliyor…" : `${formatMoney(total)} öde ve bileti al`}<Icon name="arrow" />
          </button>
        </form>
        <button type="button" className="button button--ghost button--wide" onClick={cancel} disabled={busy}>Vazgeç ve koltukları bırak</button>
      </section>
    </div>
  );
}
