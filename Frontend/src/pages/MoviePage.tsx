import { Link, useParams } from "react-router";
import { api } from "../api/client";
import type { Showtime } from "../api/types";
import { DayTabs } from "../components/DayTabs";
import { Icon } from "../components/Icon";
import { MovieMeta } from "../components/MovieMeta";
import { Poster } from "../components/Poster";
import { ShowtimeLinks } from "../components/ShowtimeLinks";
import { ErrorState, Loading } from "../components/Status";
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
  for (const showtime of today) halls.set(showtime.hallId, [...(halls.get(showtime.hallId) ?? []), showtime]);

  return (
    <>
      <section className="film-detail">
        <div className="film-detail__visual" aria-hidden="true"><Poster movie={movie} backdrop showTitle={false} /></div>
        <div className="container film-detail__inner">
          <Link to="/" className="back"><Icon name="back" />Vizyonda</Link>
          <div className="film-detail__poster">
            <Poster movie={movie} />
          </div>
          <div className="film-detail__copy">
            <h1>{movie.title}</h1>
            <MovieMeta movie={movie} />
            <p className="film-detail__director"><span className="eyebrow">Yönetmen</span><strong>{movie.director}</strong></p>
            <p className="film-detail__synopsis">{movie.description}</p>
          </div>
        </div>
      </section>

      <section className="container programme" aria-labelledby="halls-title">
        <div className="section-head">
          <h2><Icon name="calendar" /> Tarih seçimi</h2>
          <DayTabs days={days} selected={selected} onSelect={select} />
        </div>
        <h2 id="halls-title">Gösterim salonları</h2>
        {days.length === 0 && <div className="state">Bu film için planlanmış seans yok.</div>}
        <div className="hall-list">
          {[...halls].map(([hallId, items]) => (
            <article className="hall-row" key={hallId}>
              <div className="hall-row__head"><h3>{items[0].hallName}</h3><span className="badge">{items[0].hallFormat}</span></div>
              <ShowtimeLinks showtimes={items} />
            </article>
          ))}
        </div>
      </section>
    </>
  );
}
