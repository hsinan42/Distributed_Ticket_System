import type { Seat, TakenStatus } from "../../api/types";

/** Upholstery colors. The legend uses the same values as the 3D seats. */
export const seatColors = {
  Standard: "#746d79",
  Vip: "#a64e6e",
  Accessible: "#527da9",
  selected: "#f6b75e",
  held: "#596e92",
  sold: "#2e2d32",
} as const;

export function colorOf(seat: Seat, status: TakenStatus | undefined, selected: boolean) {
  if (status) return seatColors[status];
  return selected ? seatColors.selected : seatColors[seat.type];
}
