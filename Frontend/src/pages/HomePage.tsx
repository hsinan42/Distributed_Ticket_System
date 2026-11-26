import { Link } from "react-router";
import { api } from "../api/client";
import type { Movie, Showtime } from "../api/types";
import { DayTabs } from "../components/DayTabs";
import { MovieMeta } from "../components/MovieMeta";
import { Poster } from "../components/Poster";
import { ErrorState, Loading } from "../components/Status";
import { formatDuration, formatTime } from "../lib/format";
import { useAsync } from "../lib/useAsync";
import { useDays } from "../lib/useDays";

export function HomePage() {
  const catalog = useAsync(
    (signal) => Promise.all([api.movies(signal), api.showtimes(undefined, signal)]),
    [],
  );
  const [movies, showtimes] = catalog.data ?? [];
  const { days, selected, select, showtimes: today } = useDays(showtimes);

  if (catalog.loading) return <Loading label="Program hazırlanıyor…" />;
  if (catalog.error) return <ErrorState error={catalog.error} onRetry={catalog.reload} />;
  if (!movies?.length) return <div className="state">Henüz vizyonda film yok.</div>;

  const playing = movies
    .map((movie) => ({ movie, times: today.filter((x) => x.movieId === movie.id) }))
    .filter((entry) => entry.times.length > 0);
  const featured = playing[0]?.movie ?? movies[0];

  return (
    <>
      <Hero movie={featured} />
      <div className="container">
        <div className="section-head">
          <h2>Seanslar</h2>
          <DayTabs days={days} selected={selected} onSelect={select} />
        </div>
        {playing.length === 0 && <div className="state">Önümüzdeki günler için seans bulunamadı.</div>}
        <div className="movie-grid">
          {playing.map(({ movie, times }) => (
            <MovieCard key={movie.id} movie={movie} times={times} />
          ))}
        </div>
      </div>
    </>
  );
}

function Hero({ movie }: { movie: Movie }) {
  return (
    <section className="hero" style={{ "--tint": movie.primaryColor, "--accent-tint": movie.secondaryColor } as React.CSSProperties}>
      <div className="container hero__inner">
        <div className="hero__text">
          <span className="eyebrow">Bu hafta öne çıkan</span>
          <h1>{movie.title}</h1>
          <MovieMeta movie={movie} />
          <p>{movie.description}</p>
          <Link to={`/film/${movie.id}`} className="button">Seans seç</Link>
        </div>
        <div className="hero__poster">
          <Poster movie={movie} />
        </div>
      </div>
    </section>
  );
}

function MovieCard({ movie, times }: { movie: Movie; times: Showtime[] }) {
  return (
    <article className="movie-card">
      <Link to={`/film/${movie.id}`} className="movie-card__poster">
        <Poster movie={movie} />
      </Link>
      <div className="movie-card__body">
        <h3><Link to={`/film/${movie.id}`}>{movie.title}</Link></h3>
        <p className="muted">{movie.genre} · {formatDuration(movie.durationMinutes)}</p>
        <div className="times">
          {times.slice(0, 5).map((showtime) => (
            <Link key={showtime.id} to={`/seans/${showtime.id}`} className="time" title={`${showtime.hallName} · ${showtime.hallFormat}`}>
              {formatTime(showtime.startsAt)}
              <small>{showtime.hallFormat}</small>
            </Link>
          ))}
        </div>
      </div>
    </article>
  );
}
