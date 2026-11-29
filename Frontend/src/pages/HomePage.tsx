import { useState } from "react";
import { Link } from "react-router";
import { api } from "../api/client";
import type { Movie, Showtime } from "../api/types";
import { DayTabs } from "../components/DayTabs";
import { featuredTitle } from "../components/CatalogArtwork";
import { Icon } from "../components/Icon";
import { MovieMeta } from "../components/MovieMeta";
import { Poster } from "../components/Poster";
import { ShowtimeLinks } from "../components/ShowtimeLinks";
import { ErrorState, Loading } from "../components/Status";
import { formatDuration } from "../lib/format";
import { useAsync } from "../lib/useAsync";
import { useDays } from "../lib/useDays";

export function HomePage() {
  const [format, setFormat] = useState<string>();
  const catalog = useAsync(
    (signal) => Promise.all([api.movies(signal), api.showtimes(undefined, signal)]),
    [],
  );
  const [movies, showtimes] = catalog.data ?? [];
  const { days, selected, select, showtimes: today } = useDays(showtimes);

  if (catalog.loading) return <Loading label="Program hazırlanıyor…" />;
  if (catalog.error) return <ErrorState error={catalog.error} onRetry={catalog.reload} />;
  if (!movies?.length) return <div className="state">Henüz vizyonda film yok.</div>;

  const formats = [...new Set(today.map((showtime) => showtime.hallFormat))];
  const activeFormat = format && formats.includes(format) ? format : undefined;
  const playing = movies
    .map((movie) => ({ movie, times: today.filter((x) => x.movieId === movie.id) }))
    .filter((entry) => entry.times.length > 0);
  const featured = playing.find(({ movie }) => movie.title === featuredTitle) ?? playing[0];
  const ordered = featured ? [featured, ...playing.filter((entry) => entry !== featured)] : playing;
  const visible = ordered
    .map(({ movie, times }) => ({ movie, times: activeFormat ? times.filter((x) => x.hallFormat === activeFormat) : times }))
    .filter(({ times }) => times.length > 0);

  return (
    <>
      {featured && <Hero movie={featured.movie} times={featured.times} />}
      <section className="container programme" aria-labelledby="programme-title">
        <div className="section-head">
          <h2 id="programme-title"><Icon name="calendar" /> Tarih seçimi</h2>
          <DayTabs days={days} selected={selected} onSelect={select} />
        </div>
        {formats.length > 0 && (
          <div className="filters" role="group" aria-label="Salon formatı">
            <button type="button" aria-pressed={!activeFormat} onClick={() => setFormat(undefined)}>Tümü</button>
            {formats.map((item) => (
              <button key={item} type="button" aria-pressed={activeFormat === item} onClick={() => setFormat(item)}>{item}</button>
            ))}
          </div>
        )}
        {visible.length === 0 && <div className="state">Önümüzdeki günler için seans bulunamadı.</div>}
        <div className="movie-grid">
          {visible.map(({ movie, times }) => (
            <MovieCard key={movie.id} movie={movie} times={times} />
          ))}
        </div>
      </section>
    </>
  );
}

function Hero({ movie, times }: { movie: Movie; times: Showtime[] }) {
  const formats = [...new Set(times.map((showtime) => showtime.hallFormat))];
  return (
    <section className="hero" aria-labelledby="featured-title">
      <div className="hero__visual" aria-hidden="true"><Poster movie={movie} showTitle={false} backdrop /></div>
      <div className="container hero__inner">
        <span className="featured-label">Günün seçkisi</span>
        <div className="hero__text">
          <div className="hero__formats">{formats.map((item) => <span key={item} className="badge">{item}</span>)}</div>
          <h1 id="featured-title">{movie.title}</h1>
          <MovieMeta movie={movie} />
          <p>{movie.description}</p>
          <Link to={`/film/${movie.id}`} className="button"><Icon name="ticket" />Seans seç ve koltuk ayır<Icon name="arrow" /></Link>
        </div>
      </div>
    </section>
  );
}

function MovieCard({ movie, times }: { movie: Movie; times: Showtime[] }) {
  return (
    <article className="movie-card">
      <div className="movie-card__head">
        <Link to={`/film/${movie.id}`} className="movie-card__poster" tabIndex={-1} aria-hidden="true">
          <Poster movie={movie} />
        </Link>
        <div className="movie-card__body">
          <p className="movie-card__meta">{movie.genre} · {formatDuration(movie.durationMinutes)}</p>
          <h3><Link to={`/film/${movie.id}`}>{movie.title}</Link></h3>
          <span className="muted">{movie.ageRating} · {movie.releaseYear}</span>
        </div>
      </div>
      <div className="movie-card__times">
        <p className="eyebrow">Seans saatleri</p>
        <ShowtimeLinks showtimes={times} />
      </div>
    </article>
  );
}
