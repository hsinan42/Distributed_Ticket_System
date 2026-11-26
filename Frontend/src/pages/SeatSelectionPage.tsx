import { useEffect, useMemo, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { api, ApiError } from "../api/client";
import type { Hold, Seat } from "../api/types";
import { useAuth } from "../auth/AuthContext";
import { Poster } from "../components/Poster";
import { ErrorState, Loading } from "../components/Status";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";
import { SeatMap2D } from "../seating/SeatMap2D";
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
  const { user } = useAuth();
  const navigate = useNavigate();
  const showtime = useAsync((signal) => api.showtime(showtimeId, signal), [showtimeId]);
  const { taken, live, refresh } = useSeatStates(showtimeId);

  const [selected, setSelected] = useState<ReadonlySet<string>>(() => new Set(readDraft(showtimeId)));
  const [activeHold, setActiveHold] = useState<Hold | null>(null);
  const [message, setMessage] = useState<string>();
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    try {
      sessionStorage.setItem(draftKey(showtimeId), JSON.stringify([...selected]));
    } catch {
      // Storage is optional.
    }
  }, [selected, showtimeId]);

  useEffect(() => {
    setActiveHold(null);
    if (!user) return;

    const controller = new AbortController();
    api.activeHold(showtimeId, controller.signal).then(setActiveHold, () => {});
    return () => controller.abort();
  }, [showtimeId, user]);

  // Someone else was faster: drop those seats from the selection and say so.
  useEffect(() => {
    const lost = [...selected].filter((id) => taken.has(id));
    if (lost.length === 0 || busy || activeHold) return;

    setSelected((current) => new Set([...current].filter((id) => !taken.has(id))));
    setMessage("Seçtiğiniz koltuklardan biri az önce başkası tarafından tutuldu.");
  }, [taken, selected, busy, activeHold]);

  const chosen = useMemo(
    () => showtime.data?.seats.filter((seat) => selected.has(seat.ticketId)) ?? [],
    [showtime.data, selected],
  );

  if (showtime.loading) return <Loading label="Salon hazırlanıyor…" />;
  if (showtime.error || !showtime.data) return <ErrorState error={showtime.error!} onRetry={showtime.reload} />;

  const { movie, hall, seats, startsAt, canReserve } = showtime.data;
  const total = chosen.reduce((sum, seat) => sum + seat.price, 0);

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
    if (!user) {
      navigate("/giris", { state: { from: `/seans/${showtimeId}` } });
      return;
    }

    setBusy(true);
    setMessage(undefined);
    try {
      const hold = await api.createHold(chosen.map((seat) => seat.ticketId));
      setSelected(new Set());
      sessionStorage.removeItem(draftKey(showtimeId));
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
    if (!activeHold) return;
    setBusy(true);
    try {
      await api.cancelHold(activeHold.holdId);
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
  const ownSeats = new Set(activeHold?.items.map((item) => item.ticketId));
  const unavailable = new Map([...taken].filter(([id]) => !ownSeats.has(id)));

  return (
    <div className="container booking">
      <section>
        <div className="booking__head">
          <div>
            <Link to={`/film/${movie.id}`} className="back">← {movie.title}</Link>
            <h1>Koltuğunu seç</h1>
            <p className="muted">{formatDate(startsAt)} · {formatTime(startsAt)} · {hall.name} ({hall.format})</p>
          </div>
          <span className="live" data-live={live}>{live ? "Canlı" : "Bağlanıyor"}</span>
        </div>

        <SeatMap2D
          hall={hall}
          seats={seats}
          taken={unavailable}
          selected={activeHold ? ownSeats : selected}
          disabled={!canReserve || busy || activeHold !== null}
          onToggle={toggle}
        />
      </section>

      <aside className="summary">
        <div className="summary__movie">
          <Poster movie={movie} showTitle={false} />
          <div>
            <h2>{movie.title}</h2>
            <p className="muted">{formatTime(startsAt)} · {hall.name}</p>
          </div>
        </div>

        {activeHold ? (
          <div className="notice">
            <p>Bu seans için bekleyen bir koltuk seçiminiz var.</p>
            <Link to={`/odeme/${activeHold.holdId}`} className="button button--wide">Ödemeye devam et</Link>
            {!activeHold.orderId && (
              <button className="button button--ghost button--wide" onClick={release} disabled={busy}>Koltukları bırak</button>
            )}
          </div>
        ) : (
          <>
            {chosen.length === 0 ? (
              <p className="muted">Plandan en fazla {maxSeats} koltuk seçin.</p>
            ) : (
              <ul className="lines">
                {chosen.map((seat) => (
                  <li key={seat.ticketId}>
                    <button className="lines__remove" onClick={() => toggle(seat)} aria-label={`${seat.label} koltuğunu çıkar`}>×</button>
                    <span>Koltuk {seat.label}{seat.type === "Vip" && <em className="badge badge--vip">VIP</em>}</span>
                    <strong>{formatMoney(seat.price)}</strong>
                  </li>
                ))}
              </ul>
            )}
            <div className="total">
              <span>Toplam</span>
              <strong>{formatMoney(total)}</strong>
            </div>
            <button className="button button--wide" disabled={chosen.length === 0 || busy || !canReserve} onClick={reserve}>
              {busy ? "Ayrılıyor…" : user ? "Koltukları ayır" : "Giriş yap ve devam et"}
            </button>
          </>
        )}

        {!canReserve && <p className="alert" role="alert">Bu seans artık satışa kapalı.</p>}
        {message && <p className="alert" role="alert">{message}</p>}
      </aside>
    </div>
  );
}
