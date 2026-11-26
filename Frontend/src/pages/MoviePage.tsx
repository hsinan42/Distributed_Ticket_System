import { Link, useParams } from "react-router";
import { api } from "../api/client";
import type { Showtime } from "../api/types";
import { DayTabs } from "../components/DayTabs";
import { MovieMeta } from "../components/MovieMeta";
import { Poster } from "../components/Poster";
import { ErrorState, Loading } from "../components/Status";
import { formatMoney, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";
import { useDays } from "../lib/useDays";

export function MoviePage() {
  const { movieId = "" } = useParams();
  const page = useAsync(
    (signal) => Promise.all([api.movie(movieId, signal), api.showtimes(movieId, signal)]),
    [movieId],
  );
  const [movie, showtimes] = page.data ?? [];
  const { days, selected, select, showtimes: today } = useDays(showtimes);

  if (page.loading) return <Loading />;
  if (page.error || !movie) return <ErrorState error={page.error!} onRetry={page.reload} />;

  const halls = new Map<string, Showtime[]>();
  for (const showtime of today) halls.set(showtime.hallName, [...(halls.get(showtime.hallName) ?? []), showtime]);

  return (
    <>
      <section className="hero hero--movie" style={{ "--tint": movie.primaryColor, "--accent-tint": movie.secondaryColor } as React.CSSProperties}>
        <div className="container hero__inner">
          <div className="hero__poster">
            <Poster movie={movie} />
          </div>
          <div className="hero__text">
            <h1>{movie.title}</h1>
            <MovieMeta movie={movie} />
            <p>{movie.description}</p>
            <p className="muted">Yönetmen: {movie.director}</p>
          </div>
        </div>
      </section>

      <div className="container">
        <div className="section-head">
          <h2>Seans seç</h2>
          <DayTabs days={days} selected={selected} onSelect={select} />
        </div>
        {days.length === 0 && <div className="state">Bu film için planlanmış seans yok.</div>}
        {[...halls].map(([hall, items]) => (
          <div className="hall-row" key={hall}>
            <div>
              <h3>{hall}</h3>
              <span className="badge">{items[0].hallFormat}</span>
            </div>
            <div className="times">
              {items.map((showtime) => (
                <Link key={showtime.id} to={`/seans/${showtime.id}`} className="time time--large">
                  {formatTime(showtime.startsAt)}
                  <small>{formatMoney(showtime.minPrice)}'den</small>
                </Link>
              ))}
            </div>
          </div>
        ))}
      </div>
    </>
  );
}
