export interface User {
  id: string;
  email: string;
  displayName: string;
  role: "admin" | "customer";
}

export interface AuthResult {
  token: string;
  expiresAt: string;
  user: User;
}

export interface Movie {
  id: string;
  title: string;
  description: string;
  genre: string;
  director: string;
  durationMinutes: number;
  releaseYear: number;
  ageRating: string;
  primaryColor: string;
  secondaryColor: string;
  posterUrl: string | null;
}

export type NewMovie = Omit<Movie, "id">;

export interface Hall {
  id: string;
  name: string;
  format: string;
  rows: number;
  seatsPerRow: number;
  aisleAfter: number[];
  vipRows: number;
  capacity: number;
}

export interface Showtime {
  id: string;
  movieId: string;
  movieTitle: string;
  hallId: string;
  hallName: string;
  hallFormat: string;
  startsAt: string;
  minPrice: number;
}

export type SeatType = "Standard" | "Vip" | "Accessible";

export interface Seat {
  ticketId: string;
  label: string;
  row: string;
  /** 0 is the front row. */
  rowIndex: number;
  /** Grid position including walkways. */
  column: number;
  type: SeatType;
  price: number;
}

export interface ShowtimeDetail {
  id: string;
  startsAt: string;
  canReserve: boolean;
  movie: Movie;
  hall: Hall;
  seats: Seat[];
}

export type TakenStatus = "held" | "sold";

export interface SeatState {
  ticketId: string;
  status: TakenStatus | "available";
}

export interface Hold {
  holdId: string;
  eventId: string;
  userId: string;
  expiresAt: string;
  status: "Pending" | "Confirmed" | "Expired" | "Cancelled";
  orderId: string | null;
  items: { reservationId: string; ticketId: string }[];
}

export interface Order {
  id: string;
  holdId: string;
  eventId: string;
  status: "Pending" | "Completed" | "Failed";
  failureReason: string | null;
  isRefunded: boolean;
  totalAmount: number;
  currency: string;
  title: string;
  venue: string;
  startsAt: string;
  ticketCode: string | null;
  createdAt: string;
  items: { ticketId: string; seatLabel: string; price: number }[];
}
