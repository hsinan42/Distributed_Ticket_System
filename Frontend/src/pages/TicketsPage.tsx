import { Link } from "react-router";
import { api } from "../api/client";
import { ErrorState, Loading } from "../components/Status";
import { TicketStub } from "../components/TicketStub";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";

export function TicketsPage() {
  const orders = useAsync((signal) => api.orders(signal), []);

  if (orders.loading) return <Loading />;
  if (orders.error || !orders.data) return <ErrorState error={orders.error!} onRetry={orders.reload} />;

  const tickets = orders.data.filter((x) => x.status === "Completed");
  const others = orders.data.filter((x) => x.status !== "Completed");

  return (
    <div className="container narrow">
      <h1>Biletlerim</h1>
      {tickets.length === 0 && (
        <div className="state">
          <p>Henüz biletiniz yok.</p>
          <Link to="/" className="button">Filmlere göz at</Link>
        </div>
      )}
      <div className="stack">
        {tickets.map((order) => <TicketStub key={order.id} order={order} />)}
      </div>

      {others.length > 0 && (
        <>
          <h2>Tamamlanmayan işlemler</h2>
          <ul className="history">
            {others.map((order) => (
              <li key={order.id}>
                <Link to={`/siparis/${order.id}`}>
                  <span>
                    <strong>{order.title}</strong>
                    <small>{formatDate(order.startsAt)} · {formatTime(order.startsAt)}</small>
                  </span>
                  <span className="muted">{order.failureReason ?? "İşleniyor"}</span>
                  <span>{formatMoney(order.totalAmount)}</span>
                </Link>
              </li>
            ))}
          </ul>
        </>
      )}
    </div>
  );
}
