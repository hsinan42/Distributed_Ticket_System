import type { Hall, Seat, TakenStatus } from "../api/types";

/**
 * Contract of a seat picker. The 2D map implements it today; a 3D hall can implement the same
 * props and be swapped in without touching booking logic.
 */
export interface SeatPickerProps {
  hall: Hall;
  seats: Seat[];
  /** Seats that cannot be picked, by ticket id. */
  taken: ReadonlyMap<string, TakenStatus>;
  selected: ReadonlySet<string>;
  disabled?: boolean;
  onToggle: (seat: Seat) => void;
}
