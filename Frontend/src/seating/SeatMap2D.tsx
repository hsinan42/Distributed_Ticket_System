import { formatMoney } from "../lib/format";
import type { SeatPickerProps } from "./types";

const typeNames = { Standard: "Standart", Vip: "VIP", Accessible: "Engelli erişimine uygun" };
const stateNames = { held: "başkası tutuyor", sold: "satıldı" };

export function SeatMap2D({ hall, seats, taken, selected, disabled, onToggle }: SeatPickerProps) {
  const columns = hall.seatsPerRow + hall.aisleAfter.length;
  const rows = [...new Set(seats.map((seat) => seat.row))];

  return (
    <div className="seatmap">
      <div className="screen" aria-hidden="true">
        <svg viewBox="0 0 600 70" preserveAspectRatio="none">
          <path d="M10 55 Q300 -5 590 55" />
        </svg>
        <span>PERDE</span>
      </div>

      <div className="seatmap__scroll">
        <div
          className="seatmap__grid"
          role="group"
          aria-label={`${hall.name} koltuk planı`}
          style={{ gridTemplateColumns: `1.5rem repeat(${columns}, var(--seat)) 1.5rem` }}
        >
          {rows.map((row, index) => (
            <div key={row} style={{ display: "contents" }}>
              <span className="seatmap__row" style={{ gridRow: index + 1, gridColumn: 1 }}>{row}</span>
              <span className="seatmap__row" style={{ gridRow: index + 1, gridColumn: columns + 2 }}>{row}</span>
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
                {seat.label.split("-")[1]}
              </button>
            );
          })}
        </div>
      </div>

      <ul className="legend">
        <li><i className="seat" data-status="available" data-type="Standard" />Boş</li>
        <li><i className="seat" data-status="available" data-type="Vip" />VIP</li>
        <li><i className="seat" data-status="available" data-type="Accessible" />Erişilebilir</li>
        <li><i className="seat" data-status="selected" />Seçiminiz</li>
        <li><i className="seat" data-status="held" />Tutuluyor</li>
        <li><i className="seat" data-status="sold" />Satıldı</li>
      </ul>
    </div>
  );
}
