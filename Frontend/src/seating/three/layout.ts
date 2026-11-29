import type { Hall, Seat } from "../../api/types";

/**
 * Turns the hall's seat grid into positions in meters. The catalog stores rows, columns and
 * walkways but no real dimensions, so spacing and screen size are modelled per hall format.
 *
 * Axes: the screen is toward -Z, row 0 stands at z = 0 and later rows step up toward +Z.
 */
export interface Profile {
  seatPitch: number;
  rowPitch: number;
  rowRise: number;
  seatScale: [number, number, number];
  walkway: number;
  screenRatio: number;
  /** Screen width relative to the width of the seating block. */
  screenFill: number;
  /** Distance from the front row to the screen, relative to the screen width. */
  frontGap: number;
}

const standard: Profile = {
  seatPitch: 0.62, rowPitch: 1.15, rowRise: 0.3, seatScale: [1, 1, 1], walkway: 1.15,
  screenRatio: 2.39, screenFill: 0.92, frontGap: 0.5,
};

const profiles: Record<string, Profile> = {
  IMAX: { ...standard, rowRise: 0.42, screenRatio: 1.9, screenFill: 1.05, frontGap: 0.42 },
  "Gold Class": {
    ...standard, seatPitch: 0.82, rowPitch: 1.6, rowRise: 0.26, seatScale: [1.2, 1, 1.15],
    screenRatio: 2.0, screenFill: 0.95, frontGap: 0.58,
  },
};

const sideAisle = 1.4;
const eyeHeight = 1.18;
const screenBottom = 1.1;

export interface SeatPlacement {
  seat: Seat;
  x: number;
  /** Floor height of the seat's row. */
  y: number;
  z: number;
}

export interface HallLayout {
  profile: Profile;
  seats: SeatPlacement[];
  rows: { label: string; y: number; z: number }[];
  /** Centers of every walkway, side walkways included. */
  walkways: { x: number; width: number }[];
  seatingWidth: number;
  roomWidth: number;
  roomHeight: number;
  zFront: number;
  zBack: number;
  screen: { width: number; height: number; bottom: number; z: number };
}

export function layoutHall(hall: Hall, seats: Seat[]): HallLayout {
  const profile = profiles[hall.format] ?? standard;
  const { seatPitch, rowPitch, rowRise, walkway } = profile;
  const aisles = [...hall.aisleAfter].sort((a, b) => a - b);

  const span = (hall.seatsPerRow - 1) * seatPitch + aisles.length * walkway;
  const seatingWidth = span + seatPitch;
  const roomWidth = seatingWidth + sideAisle * 2;

  const placements = seats.map((seat) => {
    // The grid leaves one empty column for each walkway.
    const walkwaysBefore = aisles.filter((after, index) => after + index < seat.column).length;
    const x = (seat.column - walkwaysBefore) * seatPitch + walkwaysBefore * walkway - span / 2;
    return { seat, x, y: seat.rowIndex * rowRise, z: seat.rowIndex * rowPitch };
  });

  const rows = Array.from({ length: hall.rows }, (_, index) => ({
    label: seats.find((seat) => seat.rowIndex === index)?.row ?? String.fromCharCode(65 + index),
    y: index * rowRise,
    z: index * rowPitch,
  }));

  // Seat `after` and the next one are one walkway apart; the walkway center lies between them.
  const inner = aisles.map((after, index) => ({
    x: ((2 * after - 1) * seatPitch + (2 * index + 1) * walkway) / 2 - span / 2,
    width: walkway - seatPitch,
  }));
  const sides = [-1, 1].map((side) => ({ x: side * (seatingWidth / 2 + sideAisle / 2), width: sideAisle }));

  const width = Math.min(roomWidth - 0.8, seatingWidth * profile.screenFill);
  const height = width / profile.screenRatio;
  const screenZ = -Math.max(3.4, width * profile.frontGap);
  const lastRow = rows[rows.length - 1];

  return {
    profile,
    seats: placements,
    rows,
    walkways: [...sides, ...inner],
    seatingWidth,
    roomWidth,
    roomHeight: Math.max(screenBottom + height + 1.2, lastRow.y + 3.4),
    zFront: screenZ - 0.6,
    zBack: lastRow.z + 2,
    screen: { width, height, bottom: screenBottom, z: screenZ },
  };
}

export type Direction = "left" | "right" | "front" | "back";

/** The seat next to this one, used to move around without returning to the overview. */
export function neighborOf(layout: HallLayout, place: SeatPlacement, direction: Direction) {
  const { rowIndex, column } = place.seat;

  if (direction === "left" || direction === "right") {
    const side = direction === "left" ? -1 : 1;
    return layout.seats
      .filter(({ seat }) => seat.rowIndex === rowIndex && (seat.column - column) * side > 0)
      .sort((a, b) => (a.seat.column - b.seat.column) * side)[0];
  }

  const row = rowIndex + (direction === "front" ? -1 : 1);
  return layout.seats
    .filter(({ seat }) => seat.rowIndex === row)
    .sort((a, b) => Math.abs(a.x - place.x) - Math.abs(b.x - place.x))[0];
}

export function eyeOf(layout: HallLayout, place: SeatPlacement): [number, number, number] {
  return [place.x, place.y + eyeHeight, place.z + 0.04 * layout.profile.seatScale[2]];
}

const degrees = (radians: number) => Math.round((radians * 180) / Math.PI);

/** What the screen looks like from a seat, derived from the modelled dimensions. */
export function viewFrom(layout: HallLayout, place: SeatPlacement) {
  const [x, y, z] = eyeOf(layout, place);
  const { width, height, bottom, z: screenZ } = layout.screen;
  const depth = z - screenZ;

  const widthAngle = degrees(Math.atan2(width / 2 - x, depth) - Math.atan2(-width / 2 - x, depth));
  const sideAngle = degrees(Math.atan2(Math.abs(x), depth));
  const topAngle = degrees(Math.atan2(bottom + height - y, Math.hypot(depth, x)));

  let verdict = "Perde uzakça; görüntünün tamamı rahatça görünür.";
  if (sideAngle > 30) verdict = "Perdeye belirgin biçimde yandan bakarsınız.";
  else if (widthAngle > 72) verdict = "Perdeye çok yakın; görüntü görüş alanınızı doldurur.";
  else if (widthAngle > 55) verdict = "Perde büyük ve yakın hissedilir.";
  else if (widthAngle >= 36) verdict = "Perdeye dengeli bir mesafe.";
  if (topAngle > 35) verdict += " Üst kısım için başınızı kaldırmanız gerekebilir.";

  return { distance: Math.round(Math.hypot(depth, x)), widthAngle, verdict };
}
