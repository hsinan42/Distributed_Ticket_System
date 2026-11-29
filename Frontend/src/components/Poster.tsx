import { useId, useState } from "react";
import type { Movie } from "../api/types";
import { CatalogArtwork, hasCatalogArtwork } from "./CatalogArtwork";

function hash(text: string) {
  let value = 0;
  for (const char of text) value = (value * 31 + char.charCodeAt(0)) >>> 0;
  return value;
}

/** Draws an abstract poster from the movie's two colors when it has no image. */
export function Poster({ movie, showTitle = true, backdrop = false }: { movie: Movie; showTitle?: boolean; backdrop?: boolean }) {
  // Unique per instance: the same movie can be drawn twice on one page.
  const id = useId().replace(/:/g, "");
  const [brokenUrl, setBrokenUrl] = useState<string>();
  if (movie.posterUrl && movie.posterUrl !== brokenUrl) {
    return <img className="poster" src={movie.posterUrl} alt={backdrop ? "" : `${movie.title} afişi`}
      loading={backdrop ? "eager" : "lazy"} onError={() => setBrokenUrl(movie.posterUrl ?? undefined)} />;
  }
  if (hasCatalogArtwork(movie.title)) {
    return <CatalogArtwork title={movie.title} backdrop={backdrop} />;
  }

  const seed = hash(movie.title);
  const variant = seed % 4;
  const x = 60 + (seed % 80);

  return (
    <svg className="poster" viewBox="0 0 200 300" role="img" aria-label={`${movie.title} afişi`} preserveAspectRatio="xMidYMid slice">
      <defs>
        <linearGradient id={id} x1="0" y1="0" x2="0.35" y2="1">
          <stop offset="0" stopColor={movie.primaryColor} />
          <stop offset="1" stopColor="#07060a" />
        </linearGradient>
        <radialGradient id={`${id}-glow`}>
          <stop offset="0" stopColor={movie.secondaryColor} stopOpacity="0.95" />
          <stop offset="1" stopColor={movie.secondaryColor} stopOpacity="0" />
        </radialGradient>
      </defs>
      <rect width="200" height="300" fill={`url(#${id})`} />
      <circle cx={x} cy="95" r="110" fill={`url(#${id}-glow)`} opacity="0.55" />

      {variant === 0 && (
        <g fill="none" stroke={movie.secondaryColor}>
          {[22, 40, 60, 82].map((r) => (
            <ellipse key={r} cx={x} cy="105" rx={r} ry={r * 0.38} opacity={1 - r / 110} transform={`rotate(-24 ${x} 105)`} />
          ))}
          <circle cx={x} cy="105" r="15" fill={movie.secondaryColor} stroke="none" />
        </g>
      )}
      {variant === 1 && (
        <g fill={movie.secondaryColor}>
          {Array.from({ length: 9 }, (_, i) => (
            <rect key={i} x={14 + i * 20} y={40 + ((seed >> i) % 60)} width="9" height={150 - ((seed >> i) % 80)} opacity={0.18 + (i % 4) * 0.2} rx="4" />
          ))}
        </g>
      )}
      {variant === 2 && (
        <g>
          <path d={`M-10 210 L${x} 55 L210 210 Z`} fill={movie.secondaryColor} opacity="0.22" />
          <path d={`M20 220 L${200 - x} 105 L210 225 Z`} fill={movie.secondaryColor} opacity="0.4" />
          <circle cx={200 - x / 2} cy="62" r="20" fill={movie.secondaryColor} />
        </g>
      )}
      {variant === 3 && (
        <g fill="none" stroke={movie.secondaryColor} strokeWidth="2">
          {Array.from({ length: 11 }, (_, i) => (
            <path key={i} d={`M-10 ${55 + i * 14} Q ${x} ${20 + i * 22} 210 ${70 + i * 11}`} opacity={0.15 + (i % 5) * 0.16} />
          ))}
        </g>
      )}

      {showTitle && (
        <foreignObject x="14" y="196" width="172" height="92">
          <div className="poster__title">
            <span>{movie.title}</span>
          </div>
        </foreignObject>
      )}
    </svg>
  );
}
