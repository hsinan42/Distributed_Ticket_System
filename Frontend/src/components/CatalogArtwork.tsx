import type { CSSProperties } from "react";

interface Still {
  file: string;
  width: number;
  crop: [left: number, top: number, width: number, height: number];
}

// The exported stills include artwork within mockups. These windows show only the artwork.
const stills = new Map<string, Still>([
  ["Yörüngedeki Sessizlik", { file: "orbit", width: 512, crop: [182, 42, 144, 216] }],
  ["Son Perde", { file: "son-perde", width: 286, crop: [35, 64, 216, 324] }],
  ["Gece Vardiyası", { file: "gece-vardiyasi", width: 286, crop: [0, 12, 286, 429] }],
  ["Rüzgârın Çocukları", { file: "ruzgarin-cocuklari", width: 286, crop: [0, 48, 286, 429] }],
  ["Kayıp Rota", { file: "kayip-rota", width: 286, crop: [53, 50, 180, 270] }],
  ["Yarım Kalan Şarkı", { file: "yarim-kalan-sarki", width: 286, crop: [33, 51, 216, 324] }],
]);

const orbitalBackdrop: Still = { file: "orbit-hero", width: 286, crop: [0, 50, 286, 314] };
export const featuredTitle = "Yörüngedeki Sessizlik";

export function hasCatalogArtwork(title: string) {
  return stills.has(title);
}

export function CatalogArtwork({ title, backdrop = false }: { title: string; backdrop?: boolean }) {
  const still = title === featuredTitle && backdrop ? orbitalBackdrop : stills.get(title);
  if (!still) return null;

  const [left, top, width, height] = still.crop;
  const crop = {
    "--crop-ratio": width / height,
    "--art-left": `${-(left / width) * 100}%`,
    "--art-top": `${-(top / height) * 100}%`,
    "--art-width": `${(still.width / width) * 100}%`,
  } as CSSProperties;

  return (
    <span className={`poster artwork${backdrop ? " artwork--backdrop" : ""}`} style={crop}
      role={backdrop ? undefined : "img"} aria-label={backdrop ? undefined : `${title} afişi`} aria-hidden={backdrop || undefined}>
      <span className="artwork__frame">
        <img src={`/stills/${still.file}.jpg`} alt="" loading={backdrop ? "eager" : "lazy"} />
      </span>
    </span>
  );
}
