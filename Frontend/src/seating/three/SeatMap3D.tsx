import { Canvas } from "@react-three/fiber";
import { Suspense, useEffect, useMemo, useState } from "react";
import { NeutralToneMapping } from "three";
import type { Movie } from "../../api/types";
import { formatMoney } from "../../lib/format";
import { stateNames, typeNames } from "../labels";
import type { SeatPickerProps } from "../types";
import { CameraRig } from "./CameraRig";
import { layoutHall, neighborOf, viewFrom, type Direction, type SeatPlacement } from "./layout";
import { seatColors } from "./palette";
import { readQuality, saveQuality, type Quality } from "./quality";
import { Room } from "./Room";
import { Seats } from "./Seats";

/** Larger halls use the light seat model even on a computer. */
const detailedSeatLimit = 450;

const legend = [
  [seatColors.Standard, "Boş"],
  [seatColors.Vip, "VIP"],
  [seatColors.Accessible, "Erişilebilir"],
  [seatColors.selected, "Seçiminiz"],
  [seatColors.held, "Tutuluyor"],
  [seatColors.sold, "Satıldı"],
] as const;

const arrows: { direction: Direction; key: string; symbol: string; label: string }[] = [
  { direction: "left", key: "ArrowLeft", symbol: "←", label: "Soldaki koltuk" },
  { direction: "front", key: "ArrowUp", symbol: "↑", label: "Öndeki sıra" },
  { direction: "back", key: "ArrowDown", symbol: "↓", label: "Arkadaki sıra" },
  { direction: "right", key: "ArrowRight", symbol: "→", label: "Sağdaki koltuk" },
];

/** The hall in three dimensions: look around, sit down in a seat, then pick it. */
export function SeatMap3D({ hall, seats, taken, selected, disabled, onToggle, movie }: SeatPickerProps & { movie: Movie }) {
  const layout = useMemo(() => layoutHall(hall, seats), [hall, seats]);
  const [quality, setQuality] = useState<Quality>(readQuality);
  const [focusId, setFocusId] = useState<string | null>(null);
  const [hovered, setHovered] = useState<SeatPlacement | null>(null);
  const [ready, setReady] = useState(false);
  const [resetToken, setResetToken] = useState(0);
  const touch = useMemo(() => window.matchMedia("(pointer: coarse)").matches, []);

  const focus = layout.seats.find((place) => place.seat.ticketId === focusId) ?? null;
  const detailed = quality === "high" && seats.length <= detailedSeatLimit;

  // While sitting in a seat: Escape goes back, arrow keys move to the next seat.
  useEffect(() => {
    if (!focus) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") setFocusId(null);

      const direction = arrows.find((arrow) => arrow.key === event.key)?.direction;
      if (!direction) return;
      event.preventDefault();
      const next = neighborOf(layout, focus, direction);
      if (next) setFocusId(next.seat.ticketId);
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [layout, focus]);

  function switchQuality() {
    const next = quality === "high" ? "low" : "high";
    saveQuality(next);
    setReady(false);
    setQuality(next);
  }

  function pick(place: SeatPlacement) {
    setHovered(null);
    setFocusId(place.seat.ticketId);
  }

  return (
    <div className="hall3d">
      <div className="hall3d__view">
        <div
          className="hall3d__stage"
          role="group"
          aria-label={`${hall.name} üç boyutlu görünümü. Klavye veya ekran okuyucu için 2D planı kullanın.`}
        >
          <Canvas
            key={quality}
            frameloop="demand"
            dpr={quality === "high" ? [1, 2] : [1, 1.5]}
            gl={{ antialias: true, toneMapping: NeutralToneMapping, powerPreference: quality === "high" ? "high-performance" : "default" }}
            camera={{ fov: 46, near: 0.05, far: 300 }}
          >
            <color attach="background" args={["#07060b"]} />
            <Suspense fallback={null}>
              <Room
                layout={layout} movie={movie} caption={`${hall.name} · ${hall.format}`}
                detailed={quality === "high"} seated={focus !== null}
              />
              <Seats
                layout={layout}
                detailed={detailed}
                taken={taken}
                selected={selected}
                hoveredId={hovered?.seat.ticketId ?? null}
                focusedId={focusId}
                onHover={setHovered}
                onPick={pick}
                onReady={() => setReady(true)}
              />
            </Suspense>
            <CameraRig layout={layout} focus={focus} resetToken={resetToken} />
          </Canvas>

          {!ready && (
            <div className="hall3d__loading" role="status">
              <div className="spinner spinner--large" />
              3D salon hazırlanıyor…
            </div>
          )}

          <p className="hall3d__hint">
            {focus
              ? "Etrafa bakmak için sürükleyin"
              : touch
                ? "Sürükleyin, iki parmakla yaklaşın, koltuğa dokunun"
                : "Sürükleyin, tekerlekle yaklaşın, koltuğa tıklayın"}
          </p>

          <div className="hall3d__tools">
            {!focus && (
              <button type="button" onClick={() => setResetToken((token) => token + 1)}>Görünümü sıfırla</button>
            )}
            <button type="button" onClick={switchQuality}>Kalite: {quality === "high" ? "Yüksek" : "Hafif"}</button>
          </div>

          {!focus && hovered && <SeatSummary place={hovered} status={taken.get(hovered.seat.ticketId)} />}
        </div>

        {focus && (
          <SeatCard
            place={focus}
            view={viewFrom(layout, focus)}
            status={taken.get(focus.seat.ticketId)}
            selected={selected.has(focus.seat.ticketId)}
            disabled={disabled}
            neighbor={(direction) => neighborOf(layout, focus, direction)}
            onMove={pick}
            onToggle={() => onToggle(focus.seat)}
            onClose={() => setFocusId(null)}
          />
        )}
      </div>

      <ul className="legend">
        {legend.map(([color, name]) => (
          <li key={name}><i className="hall3d__swatch" style={{ background: color }} />{name}</li>
        ))}
      </ul>
    </div>
  );
}

type Status = ReturnType<SeatPickerProps["taken"]["get"]>;

function SeatSummary({ place, status }: { place: SeatPlacement; status: Status }) {
  const { seat } = place;
  return (
    <div className="hall3d__tooltip">
      <strong>Koltuk {seat.label}</strong>
      <span>{typeNames[seat.type]} · {status ? stateNames[status] : formatMoney(seat.price)}</span>
    </div>
  );
}

function SeatCard({ place, view, status, selected, disabled, neighbor, onMove, onToggle, onClose }: {
  place: SeatPlacement;
  view: ReturnType<typeof viewFrom>;
  status: Status;
  selected: boolean;
  disabled?: boolean;
  neighbor: (direction: Direction) => SeatPlacement | undefined;
  onMove: (place: SeatPlacement) => void;
  onToggle: () => void;
  onClose: () => void;
}) {
  const { seat } = place;

  return (
    <div className="hall3d__card" aria-live="polite">
      <div className="hall3d__card-head">
        <strong>Koltuk {seat.label}</strong>
        <span>{typeNames[seat.type]} · {formatMoney(seat.price)}</span>
      </div>
      <p>
        Perdeye yaklaşık {view.distance} m, görüş alanınızda yaklaşık {view.widthAngle}° genişlik.
        <br />
        {view.verdict}
      </p>
      <div className="hall3d__card-actions">
        <button type="button" className="button button--small" disabled={disabled || status !== undefined} onClick={onToggle}>
          {status
            ? status === "sold" ? "Satıldı" : "Başkası tutuyor"
            : selected
              ? disabled ? "Sizin için ayrıldı" : "Seçimi kaldır"
              : "Bu koltuğu seç"}
        </button>
        <button type="button" className="button button--ghost button--small" onClick={onClose}>Salona dön</button>
      </div>
      <div className="hall3d__arrows" role="group" aria-label="Yan koltuğa geç">
        {arrows.map(({ direction, label, symbol }) => {
          const next = neighbor(direction);
          return (
            <button
              key={direction} type="button" disabled={!next} title={label} aria-label={label}
              onClick={() => next && onMove(next)}
            >
              {symbol}
            </button>
          );
        })}
      </div>
    </div>
  );
}
