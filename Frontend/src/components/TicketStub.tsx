import type { Order } from "../api/types";
import { formatDate, formatMoney, formatTime } from "../lib/format";

/** Decorative bars derived from the ticket code. Not a scannable barcode. */
function Bars({ code }: { code: string }) {
  let x = 0;
  const bars = [...code.repeat(3)].map((char, index) => {
    const width = 1 + ((char.charCodeAt(0) + index) % 3);
    const bar = <rect key={index} x={x} width={width} height="40" />;
    x += width + 2;
    return bar;
  });

  return (
    <svg className="bars" viewBox={`0 0 ${x} 40`} preserveAspectRatio="none" aria-hidden="true">
      {bars}
    </svg>
  );
}

export function TicketStub({ order }: { order: Order }) {
  return (
    <article className="ticket">
      <div className="ticket__main">
        <span className="eyebrow">Perde Sineması</span>
        <h3>{order.title}</h3>
        <dl>
          <div><dt>Tarih</dt><dd>{formatDate(order.startsAt)}</dd></div>
          <div><dt>Saat</dt><dd>{formatTime(order.startsAt)}</dd></div>
          <div><dt>Salon</dt><dd>{order.venue}</dd></div>
          <div><dt>Koltuk</dt><dd>{order.items.map((item) => item.seatLabel).join(", ")}</dd></div>
        </dl>
      </div>
      <div className="ticket__side">
        <strong>{formatMoney(order.totalAmount)}</strong>
        <Bars code={order.ticketCode ?? order.id} />
        <code>{order.ticketCode}</code>
      </div>
    </article>
  );
}
