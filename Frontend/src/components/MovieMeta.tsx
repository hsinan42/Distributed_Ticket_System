import type { Movie } from "../api/types";
import { formatDuration } from "../lib/format";

/** Age rating, genre, length and year of a movie, shown under its title. */
export function MovieMeta({ movie }: { movie: Movie }) {
  return (
    <ul className="meta">
      <li className="badge">{movie.ageRating}</li>
      <li>{movie.genre}</li>
      <li>{formatDuration(movie.durationMinutes)}</li>
      <li>{movie.releaseYear}</li>
    </ul>
  );
}
