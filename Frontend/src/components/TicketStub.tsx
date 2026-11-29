import { useState } from "react";
import type { Order } from "../api/types";
import { formatDate, formatMoney, formatTime } from "../lib/format";
import { CatalogArtwork, hasCatalogArtwork } from "./CatalogArtwork";
import { Icon } from "./Icon";

export function TicketStub({ order }: { order: Order }) {
  const [copyMessage, setCopyMessage] = useState("");
  const code = order.ticketCode;
  const hasArtwork = hasCatalogArtwork(order.title);

  async function copyCode() {
    if (!code) return;
    try {
      await navigator.clipboard.writeText(code);
      setCopyMessage("Bilet kodu kopyalandı.");
    } catch {
      setCopyMessage("Bilet kodunu seçip kopyalayabilirsiniz.");
    }
  }

  return (
    <article className="ticket">
      <div className="ticket__main">
        <div className="ticket__heading">
          {hasArtwork && <CatalogArtwork title={order.title} />}
          <div><span className="eyebrow">Nocturne · {order.venue}</span><h3>{order.title}</h3></div>
        </div>
        <dl>
          <div><dt>Tarih ve saat</dt><dd>{formatDate(order.startsAt)} · {formatTime(order.startsAt)}</dd></div>
          <div><dt>Salon</dt><dd>{order.venue}</dd></div>
        </dl>
      </div>
      <div className="ticket__stub">
        <dl className="ticket__seats">
          <div><dt>Ayrılan koltuklar</dt><dd>{order.items.map((item) => item.seatLabel).join(", ")}</dd></div>
          <div><dt>Tutar</dt><dd>{formatMoney(order.totalAmount)}</dd></div>
        </dl>
        {code && (
          <div className="ticket__code">
            <div><span className="eyebrow">Bilet kodu</span><code>{code}</code></div>
            <button type="button" className="icon-button" aria-label="Bilet kodunu kopyala" onClick={copyCode}><Icon name="copy" /></button>
            <p className="muted" role="status">{copyMessage || "Gişede bu kodu gösterin."}</p>
          </div>
        )}
      </div>
    </article>
  );
}
