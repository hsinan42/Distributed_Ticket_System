import { useState } from "react";
import { Link } from "react-router";
import { api } from "../api/client";
import { ErrorState, Loading } from "../components/Status";
import { TicketStub } from "../components/TicketStub";
import { Icon } from "../components/Icon";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";

export function TicketsPage() {
  const orders = useAsync((signal) => api.orders(signal), []);
  const [section, setSection] = useState<"active" | "archive" | "incomplete">("active");

  if (orders.loading) return <Loading />;
  if (orders.error || !orders.data) return <ErrorState error={orders.error!} onRetry={orders.reload} />;

  const tickets = orders.data.filter((x) => x.status === "Completed");
  const now = Date.now();
  const active = tickets.filter((order) => Date.parse(order.startsAt) >= now);
  const archive = tickets.filter((order) => Date.parse(order.startsAt) < now);
  const others = orders.data.filter((x) => x.status !== "Completed");
  const groups = [
    { id: "active", label: "Aktif bilet", items: active },
    { id: "archive", label: "Arşiv", items: archive },
    { id: "incomplete", label: "Açık işlemler", items: others },
  ] as const;
  const displayed = section === "active" ? active : archive;

  return (
    <div className="container tickets-page">
      <header className="page-head"><h1>Biletlerim</h1><p className="muted">Biletlerinizi ve sipariş durumunu görüntüleyin.</p></header>
      <div className="tabs tabs--tickets" role="group" aria-label="Bilet bölümleri">
        {groups.map((group) => (
          <button type="button" key={group.id} aria-pressed={section === group.id} onClick={() => setSection(group.id)}>
            {group.label} <span>{group.items.length}</span>
          </button>
        ))}
      </div>

      {section === "incomplete" ? (
        others.length === 0 ? <div className="state state--panel"><p>Tamamlanmayan işleminiz yok.</p></div> : (
          <ul className="history" aria-label="Tamamlanmayan işlemler">
            {others.map((order) => (
              <li key={order.id}>
                <Link to={`/siparis/${order.id}`}>
                  <span>
                    <strong>{order.title}</strong>
                    <small>{formatDate(order.startsAt)} · {formatTime(order.startsAt)}</small>
                  </span>
                  <span className={order.status === "Failed" ? "history__failed" : "muted"}>{order.failureReason ?? (order.status === "Failed" ? "Başarısız" : "İşleniyor")}</span>
                  <span className="history__price">{formatMoney(order.totalAmount)} <Icon name="arrow" /></span>
                </Link>
              </li>
            ))}
          </ul>
        )
      ) : displayed.length === 0 ? (
        <div className="state state--panel">
          <span className="mark"><Icon name="ticket" /></span>
          <p>{section === "active" ? "Henüz aktif biletiniz yok." : "Arşivlenecek biletiniz yok."}</p>
          <Link to="/" className="button">Filmlere göz at</Link>
        </div>
      ) : (
        <div className="ticket-grid">{displayed.map((order) => <TicketStub key={order.id} order={order} />)}</div>
      )}
    </div>
  );
}
