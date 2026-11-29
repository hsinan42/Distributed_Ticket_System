import { useEffect, useId, useRef, useState } from "react";
import { Icon } from "../components/Icon";
import { formatMoney } from "../lib/format";
import { stateNames, typeNames } from "./labels";
import type { SeatPickerProps } from "./types";

export function SeatMap2D({ hall, seats, taken, selected, disabled, onToggle }: SeatPickerProps) {
  const columns = hall.seatsPerRow + hall.aisleAfter.length;
  const aisleColumns = new Set(hall.aisleAfter.map((after, index) => after + index));
  const seatColumns = Array.from({ length: columns }, (_, index) => aisleColumns.has(index) ? "var(--aisle)" : "var(--seat)");
  const rows = [...new Set(seats.map((seat) => seat.row))];
  const scroll = useRef<HTMLDivElement>(null);
  const hintId = useId();
  const [canScroll, setCanScroll] = useState(false);

  useEffect(() => {
    const element = scroll.current;
    if (!element) return;
    const measure = () => setCanScroll(element.scrollWidth > element.clientWidth + 1);
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, [columns]);

  return (
    <div className="seatmap">
      <div className="screen" aria-hidden="true">
        <svg viewBox="0 0 600 70" preserveAspectRatio="none">
          <path d="M10 55 Q300 -5 590 55" />
        </svg>
        <span>Sinema perdesi</span>
      </div>

      {canScroll && <p className="seatmap__hint" id={hintId}>Tüm koltukları görmek için planı yana kaydırın.</p>}
      <div className="seatmap__scroll" ref={scroll} tabIndex={canScroll ? 0 : undefined}
        role={canScroll ? "region" : undefined} aria-label={canScroll ? "Kaydırılabilir koltuk planı" : undefined}
        aria-describedby={canScroll ? hintId : undefined}>
        <div
          className="seatmap__grid"
          role="group"
          aria-label={`${hall.name} koltuk planı`}
          style={{ gridTemplateColumns: `1.25rem ${seatColumns.join(" ")} 1.25rem` }}
        >
          {rows.map((row, index) => (
            <div key={row} style={{ display: "contents" }}>
              <span className="seatmap__row" aria-hidden="true" style={{ gridRow: index + 1, gridColumn: 1 }}>{row}</span>
              <span className="seatmap__row" aria-hidden="true" style={{ gridRow: index + 1, gridColumn: columns + 2 }}>{row}</span>
            </div>
          ))}
          {seats.map((seat) => {
            const status = taken.get(seat.ticketId);
            const isSelected = selected.has(seat.ticketId);
            const label = `${seat.label}, ${typeNames[seat.type]}, ${formatMoney(seat.price)}${status ? `, ${stateNames[status]}` : ""}`;

            return (
              <button
                key={seat.ticketId}
                type="button"
                className="seat"
                data-type={seat.type}
                data-status={status ?? (isSelected ? "selected" : "available")}
                style={{ gridRow: seat.rowIndex + 1, gridColumn: seat.column + 2 }}
                disabled={disabled || status !== undefined}
                aria-pressed={isSelected}
                aria-label={label}
                title={label}
                onClick={() => onToggle(seat)}
              >
                {seat.type === "Accessible" ? <Icon name="accessible" /> : seat.label.split("-")[1]}
              </button>
            );
          })}
        </div>
      </div>

      <ul className="legend">
        <li><i className="seat" data-status="available" data-type="Standard" />Standart</li>
        <li><i className="seat" data-status="selected" />Seçiminiz</li>
        <li><i className="seat" data-status="held" />Tutuluyor</li>
        <li><i className="seat" data-status="sold" />Satıldı</li>
        <li><i className="seat" data-status="available" data-type="Vip" />VIP</li>
        <li><i className="seat" data-status="available" data-type="Accessible"><Icon name="accessible" /></i>Erişilebilir</li>
      </ul>
    </div>
  );
}
