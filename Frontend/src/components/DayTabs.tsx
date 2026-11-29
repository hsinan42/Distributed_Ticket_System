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
    <div className="days" role="group" aria-label="Gün seçimi">
      {days.map(({ key, sample }) => {
        const label = dayLabel(sample);
        return (
          <button
            key={key}
            type="button"
            aria-pressed={key === selected}
            className="days__item"
            onClick={() => onSelect(key)}
          >
            <span>{label.top}</span>
            <strong>{label.day}</strong>
            <small>{label.month}</small>
          </button>
        );
      })}
    </div>
  );
}
