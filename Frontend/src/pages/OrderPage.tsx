import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import { api, ApiError } from "../api/client";
import type { Order } from "../api/types";
import { BookingSteps } from "../components/BookingSummary";
import { Icon } from "../components/Icon";
import { ErrorState, Loading } from "../components/Status";
import { TicketStub } from "../components/TicketStub";

/** Follows an order until the asynchronous payment flow reaches a result. */
export function OrderPage() {
  const { orderId = "" } = useParams();
  return <OrderStatus key={orderId} orderId={orderId} />;
}

function OrderStatus({ orderId }: { orderId: string }) {
  const [order, setOrder] = useState<Order>();
  const [error, setError] = useState<Error>();
  const [attempt, setAttempt] = useState(0);
  const [disconnected, setDisconnected] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    let timer: number;
    let delay = 600;

    setError(undefined);

    async function poll() {
      try {
        const next = await api.order(orderId, controller.signal);
        if (controller.signal.aborted) return;
        setOrder(next);
        setDisconnected(false);
        if (next.status !== "Pending") return;
      } catch (cause) {
        if (controller.signal.aborted) return;
        // Keep waiting through short outages; stop on errors that will not fix themselves.
        if (cause instanceof ApiError && cause.status >= 400 && cause.status < 500) {
          setError(cause);
          return;
        }
        setDisconnected(true);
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
  if (!order && !disconnected) return <Loading label="Sipariş durumu alınıyor…" />;

  if (!order || order.status === "Pending") {
    return (
      <div className="state state--panel" role="status">
        <BookingSteps current="Sonuç" />
        <span className="spinner spinner--large" aria-hidden="true" />
        <h1>Ödemeniz işleniyor</h1>
        <p className="muted">{disconnected ? "Bağlantı kesildi. Sipariş durumu tekrar kontrol ediliyor." : "Demo ödemenin sonucu bekleniyor. Bu sayfa kendiliğinden güncellenir."}</p>
      </div>
    );
  }

  if (order.status === "Failed") {
    return (
      <div className="state state--panel">
        <BookingSteps current="Sonuç" />
        <div className="mark mark--fail"><Icon name="close" /></div>
        <h1>Satın alma tamamlanamadı</h1>
        <p className="alert">{order.failureReason ?? "İşlem başarısız oldu."}</p>
        <p className="muted">
          {order.isRefunded ? "Demo ödeme tutarı iade edildi." : "Bu işlem için bilet oluşturulmadı."}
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
      <BookingSteps current="Sonuç" />
      <div className="success__head">
        <div className="mark"><Icon name="check" /></div>
        <h1>İyi seyirler!</h1>
        <p className="muted">Biletiniz hazır.</p>
      </div>
      <TicketStub order={order} />
      <div className="state__actions">
        <Link to="/biletlerim" className="button"><Icon name="ticket" /> Biletlerime git</Link>
        <Link to="/" className="button button--ghost">Ana sayfa</Link>
      </div>
    </div>
  );
}
