import type { Movie } from "../api/types";
import { formatDate, formatTime } from "../lib/format";
import { Poster } from "./Poster";

export function BookingMovie({ movie, hallName, hallFormat, startsAt }: {
  movie: Movie;
  hallName: string;
  hallFormat: string;
  startsAt: string;
}) {
  return (
    <div className="summary__movie">
      <Poster movie={movie} showTitle={false} />
      <div>
        <span className="badge badge--format">{hallName} · {hallFormat}</span>
        <h2>{movie.title}</h2>
        <p className="muted">{formatDate(startsAt)} · {formatTime(startsAt)}</p>
      </div>
    </div>
  );
}

const steps = ["Koltuk", "Giriş", "Demo ödeme", "Sonuç"] as const;

export function BookingSteps({ current }: { current: (typeof steps)[number] }) {
  return (
    <ol className="booking-steps" aria-label="Satın alma adımları">
      {steps.map((step, index) => (
        <li key={step} aria-current={step === current ? "step" : undefined}>
          <span aria-hidden="true">{index + 1}</span>{step}
        </li>
      ))}
    </ol>
  );
}
