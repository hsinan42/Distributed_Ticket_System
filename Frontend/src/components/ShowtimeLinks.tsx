import { Link } from "react-router";
import type { Showtime } from "../api/types";
import { formatMoney, formatTime } from "../lib/format";

export function ShowtimeLinks({ showtimes }: { showtimes: Showtime[] }) {
  return (
    <div className="times">
      {showtimes.map((showtime) => (
        <Link key={showtime.id} to={`/seans/${showtime.id}`} className="time"
          title={`${showtime.hallName} · ${showtime.hallFormat}`}>
          <strong>{formatTime(showtime.startsAt)}</strong>
          <small>{formatMoney(showtime.minPrice)}</small>
          <span>{showtime.hallFormat}</span>
        </Link>
      ))}
    </div>
  );
}
