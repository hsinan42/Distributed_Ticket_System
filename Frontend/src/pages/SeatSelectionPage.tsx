import { useEffect, useMemo, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, ApiError } from "../api/client";
import type { Hold, Seat } from "../api/types";
import { useAuth } from "../auth/AuthContext";
import { BookingMovie } from "../components/BookingSummary";
import { Icon } from "../components/Icon";
import { ErrorState, Loading } from "../components/Status";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";
import { formatCountdown, useCountdown } from "../lib/useCountdown";
import { SeatPicker } from "../seating/SeatPicker";
import { useSeatStates } from "../seating/useSeatStates";

const maxSeats = 6;

// A selection survives the trip to the login page.
const draftKey = (eventId: string) => `perde.seats.${eventId}`;

function readDraft(eventId: string): string[] {
  try {
    return JSON.parse(sessionStorage.getItem(draftKey(eventId)) ?? "[]");
  } catch {
    return [];
  }
}

export function SeatSelectionPage() {
  const { showtimeId = "" } = useParams();
  return <SeatSelection key={showtimeId} showtimeId={showtimeId} />;
}

function SeatSelection({ showtimeId }: { showtimeId: string }) {
  const { user } = useAuth();
  const navigate = useNavigate();
  const showtime = useAsync((signal) => api.showtime(showtimeId, signal), [showtimeId]);
  const { taken, live, ready, error: availabilityError, refresh } = useSeatStates(showtimeId);

  const [selected, setSelected] = useState<ReadonlySet<string>>(() => new Set(readDraft(showtimeId)));
  const [activeHold, setActiveHold] = useState<Hold | null>(null);
  const [checkedUser, setCheckedUser] = useState<string>();
  const [message, setMessage] = useState<string>();
  const [busy, setBusy] = useState(false);
  const userId = user?.id;
  const checkingHold = Boolean(userId && checkedUser !== userId);
  const currentHold = activeHold?.userId === userId ? activeHold : null;
  const remaining = useCountdown(currentHold && !currentHold.orderId ? currentHold.expiresAt : undefined);

  useEffect(() => {
    try {
      sessionStorage.setItem(draftKey(showtimeId), JSON.stringify([...selected]));
    } catch {
      // Storage is optional.
    }
  }, [selected, showtimeId]);

  useEffect(() => {
    setActiveHold(null);
    setCheckedUser(undefined);
    if (!userId) return;

    const controller = new AbortController();
    api.activeHold(showtimeId, controller.signal)
      .then((hold) => { if (!controller.signal.aborted) setActiveHold(hold); }, () => {})
      .finally(() => { if (!controller.signal.aborted) setCheckedUser(userId); });
    return () => controller.abort();
  }, [showtimeId, userId]);

  useEffect(() => {
    if (!currentHold || currentHold.orderId || remaining > 0) return;
    setActiveHold(null);
    setMessage("Ayırma süreniz doldu. Koltukları yeniden seçebilirsiniz.");
    refresh().catch(() => {});
  }, [currentHold, remaining, refresh]);

  // Someone else was faster: drop those seats from the selection and say so.
  useEffect(() => {
    const lost = [...selected].filter((id) => taken.has(id));
    if (lost.length === 0 || busy || currentHold || checkingHold) return;

    setSelected((current) => new Set([...current].filter((id) => !taken.has(id))));
    setMessage("Seçtiğiniz koltuklardan biri az önce başkası tarafından tutuldu.");
  }, [taken, selected, busy, currentHold, checkingHold]);

  const ownSeats = useMemo(() => new Set(currentHold?.items.map((item) => item.ticketId)), [currentHold]);
  const selectedSeats = currentHold ? ownSeats : selected;

  const chosen = useMemo(
    () => showtime.data?.seats.filter((seat) => selectedSeats.has(seat.ticketId)) ?? [],
    [showtime.data, selectedSeats],
  );

  if (showtime.loading) return <Loading label="Salon hazırlanıyor…" />;
  if (showtime.error || !showtime.data) return <ErrorState error={showtime.error!} onRetry={showtime.reload} />;

  const { movie, hall, seats, startsAt, canReserve } = showtime.data;
  const total = chosen.reduce((sum, seat) => sum + seat.price, 0);
  const available = seats.filter((seat) => !taken.has(seat.ticketId)).length;

  function toggle(seat: Seat) {
    setMessage(undefined);
    setSelected((current) => {
      const next = new Set(current);
      if (next.delete(seat.ticketId)) return next;
      if (next.size >= maxSeats) {
        setMessage(`Tek seferde en fazla ${maxSeats} koltuk seçebilirsiniz.`);
        return current;
      }
      return next.add(seat.ticketId);
    });
  }

  async function reserve() {
    if (busy || !ready || checkingHold || currentHold || !canReserve || chosen.length === 0) return;
    if (!user) {
      navigate("/giris", { state: { from: `/seans/${showtimeId}` } });
      return;
    }

    setBusy(true);
    setMessage(undefined);
    try {
      const hold = await api.createHold(chosen.map((seat) => seat.ticketId));
      setSelected(new Set());
      try { sessionStorage.removeItem(draftKey(showtimeId)); } catch { /* Storage is optional. */ }
      navigate(`/odeme/${hold.holdId}`);
    } catch (error) {
      setMessage((error as Error).message);
      if (error instanceof ApiError && error.status === 409) {
        await refresh().catch(() => {});
        setActiveHold(await api.activeHold(showtimeId).catch(() => null));
      }
    } finally {
      setBusy(false);
    }
  }

  async function release() {
    if (!currentHold || currentHold.orderId || busy) return;
    setBusy(true);
    try {
      await api.cancelHold(currentHold.holdId);
      setActiveHold(null);
      setMessage(undefined);
      await refresh();
    } catch (error) {
      setMessage((error as Error).message);
    } finally {
      setBusy(false);
    }
  }

  // The user's own held seats are highlighted instead of looking taken.
  const unavailable = new Map([...taken].filter(([id]) => !ownSeats.has(id)));

  return (
    <div className="container booking booking--seats">
      <section>
        <Link to={`/film/${movie.id}`} className="back"><Icon name="back" /> Filme ve seanslara dön</Link>
        <div className="booking__head">
          <div>
            <div className="booking__badges">
              <span className="live" data-live={live} role="status">{live ? "Canlı bağlantı" : "Bağlanıyor"}</span>
              <span className="badge badge--format">{hall.format}</span>
            </div>
            <h1>{movie.title}</h1>
            <p className="booking__details"><Icon name="film" />{hall.name}<span aria-hidden="true">·</span><Icon name="clock" />{formatDate(startsAt)} · {formatTime(startsAt)}</p>
          </div>
          {canReserve && <p className="availability"><span>Kalan koltuk</span><strong>{ready ? `${available} / ${seats.length}` : "—"}</strong></p>}
        </div>

        <SeatPicker
          movie={movie}
          hall={hall}
          seats={seats}
          taken={unavailable}
          selected={selectedSeats}
          disabled={!canReserve || !ready || busy || checkingHold || currentHold !== null}
          onToggle={toggle}
        />
        {availabilityError && (
          <div className="notice inline-status" role="status">
            <span>Koltuk durumları güncellenemedi.</span>
            <button type="button" className="button button--ghost button--small" onClick={() => refresh().catch(() => {})}>Tekrar dene</button>
          </div>
        )}
      </section>

      <aside className="summary" aria-label="Koltuk seçimi özeti">
        <BookingMovie movie={movie} hallName={hall.name} hallFormat={hall.format} startsAt={startsAt} />
        {chosen.length === 0 ? (
          <p className="muted">Plandan en fazla {maxSeats} koltuk seçin.</p>
        ) : (
          <ul className="lines">
            {chosen.map((seat) => (
              <li key={seat.ticketId}>
                {!currentHold && <button type="button" className="lines__remove" disabled={busy}
                  onClick={() => toggle(seat)} aria-label={`${seat.label} koltuğunu çıkar`}><Icon name="close" /></button>}
                <span>Koltuk {seat.label}{seat.type === "Vip" && <em className="badge badge--vip">VIP</em>}</span>
                <strong>{formatMoney(seat.price)}</strong>
              </li>
            ))}
          </ul>
        )}

        {!canReserve && <p className="alert" role="alert">Bu seans artık satışa kapalı.</p>}
        {message && <p className="alert" role="alert">{message}</p>}
        {currentHold && !currentHold.orderId && (
          <p className="notice inline-status"><span>Sizin için ayrıldı</span>
            <button type="button" className="button button--ghost button--small" onClick={release} disabled={busy}>Koltukları bırak</button>
          </p>
        )}
        <div className="summary__action">
          {currentHold && !currentHold.orderId && <p className="timer timer--compact" data-urgent={remaining < 60}><Icon name="clock" /> Kalan ayırma süresi <strong>{formatCountdown(remaining)}</strong></p>}
          <div className="total" aria-live="polite">
            <span>{chosen.length > 0 ? `${chosen.length} koltuk · ${chosen.map((seat) => seat.label).join(", ")}` : "Koltuk seçin"}</span>
            <strong>{formatMoney(total)}</strong>
          </div>
          {currentHold ? (
            <Link to={currentHold.orderId ? `/siparis/${currentHold.orderId}` : `/odeme/${currentHold.holdId}`} className="button button--warm button--wide">
              {currentHold.orderId ? "Siparişi görüntüle" : "Ödemeye devam et"}<Icon name="arrow" />
            </Link>
          ) : (
            <button type="button" className="button button--warm button--wide"
              disabled={chosen.length === 0 || busy || checkingHold || !ready || !canReserve} onClick={reserve}>
              {busy ? "Ayrılıyor…" : user ? "Koltukları ayır ve devam et" : "Giriş yap ve devam et"}<Icon name="arrow" />
            </button>
          )}
        </div>
      </aside>
    </div>
  );
}
