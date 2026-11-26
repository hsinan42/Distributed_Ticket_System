import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import { api, ApiError } from "../api/client";
import type { Order } from "../api/types";
import { ErrorState, Loading } from "../components/Status";
import { TicketStub } from "../components/TicketStub";

/** Follows an order until the asynchronous payment flow reaches a result. */
export function OrderPage() {
  const { orderId = "" } = useParams();
  const [order, setOrder] = useState<Order>();
  const [error, setError] = useState<Error>();
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    let timer: number;
    let delay = 600;

    setError(undefined);

    async function poll() {
      try {
        const next = await api.order(orderId, controller.signal);
        setOrder(next);
        if (next.status !== "Pending") return;
      } catch (cause) {
        if (controller.signal.aborted) return;
        // Keep waiting through short outages; stop on errors that will not fix themselves.
        if (cause instanceof ApiError && cause.status >= 400 && cause.status < 500) {
          setError(cause);
          return;
        }
      }
      delay = Math.min(delay * 1.3, 4000);
      timer = window.setTimeout(poll, delay);
    }

    poll();

    return () => {
      controller.abort();
      window.clearTimeout(timer);
    };
  }, [orderId, attempt]);

  if (error) return <ErrorState error={error} onRetry={() => setAttempt((x) => x + 1)} />;
  if (!order) return <Loading />;

  if (order.status === "Pending") {
    return (
      <div className="state">
        <span className="spinner spinner--large" aria-hidden="true" />
        <h1>Ödemeniz işleniyor</h1>
        <p className="muted">Koltuklar kilitlendi, ödeme sağlayıcısından yanıt bekleniyor. Bu sayfa kendiliğinden güncellenir.</p>
      </div>
    );
  }

  if (order.status === "Failed") {
    return (
      <div className="state">
        <div className="mark mark--fail" aria-hidden="true">✕</div>
        <h1>Satın alma tamamlanamadı</h1>
        <p>{order.failureReason}</p>
        <p className="muted">
          {order.isRefunded ? "Çekilen tutar iade edildi." : "Hesabınızdan tutar çekilmedi."} Koltuklar tekrar satışa açılır.
        </p>
        <div className="state__actions">
          <Link to={`/seans/${order.eventId}`} className="button">Koltukları yeniden seç</Link>
          <Link to="/" className="button button--ghost">Ana sayfa</Link>
        </div>
      </div>
    );
  }

  return (
    <div className="container narrow success">
      <div className="mark" aria-hidden="true">✓</div>
      <h1>İyi seyirler!</h1>
      <p className="muted">Biletiniz hazır. Gişede bilet kodunu göstermeniz yeterli.</p>
      <TicketStub order={order} />
      <div className="state__actions">
        <Link to="/biletlerim" className="button">Biletlerim</Link>
        <Link to="/" className="button button--ghost">Ana sayfa</Link>
      </div>
    </div>
  );
}
