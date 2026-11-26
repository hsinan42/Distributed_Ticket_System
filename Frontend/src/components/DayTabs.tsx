import { dayLabel } from "../lib/format";

export function DayTabs({
  days,
  selected,
  onSelect,
}: {
  /** One showtime timestamp per day, in order, with its day key. */
  days: { key: string; sample: string }[];
  selected: string;
  onSelect: (key: string) => void;
}) {
  return (
    <div className="days" role="tablist" aria-label="Gün seçimi">
      {days.map(({ key, sample }) => {
        const label = dayLabel(sample);
        return (
          <button
            key={key}
            role="tab"
            aria-selected={key === selected}
            className="days__item"
            onClick={() => onSelect(key)}
          >
            <strong>{label.top}</strong>
            <span>{label.bottom}</span>
          </button>
        );
      })}
    </div>
  );
}
