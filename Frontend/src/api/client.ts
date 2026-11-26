import type {
  AuthResult,
  Hall,
  Hold,
  Movie,
  NewMovie,
  Order,
  SeatState,
  Showtime,
  ShowtimeDetail,
  User,
} from "./types";

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly problem: Record<string, unknown> = {},
  ) {
    super(message);
  }
}

let token: string | null = null;
let onUnauthorized: () => void = () => {};

export function configureAuth(nextToken: string | null, handleUnauthorized: () => void) {
  token = nextToken;
  onUnauthorized = handleUnauthorized;
}

interface RequestOptions {
  method?: "GET" | "POST" | "PUT" | "DELETE";
  body?: unknown;
  headers?: Record<string, string>;
  signal?: AbortSignal;
}

function describe(status: number, body: any): string {
  if (body?.errors) return Object.values(body.errors).flat().join(" ");
  if (body?.detail) return body.detail;
  if (status === 429) return "Çok fazla deneme yaptınız. Bir dakika sonra tekrar deneyin.";
  if (status >= 500) return "Sunucuya şu anda ulaşılamıyor. Biraz sonra tekrar deneyin.";
  return "İstek tamamlanamadı.";
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const headers: Record<string, string> = { Accept: "application/json", ...options.headers };
  if (options.body !== undefined) headers["Content-Type"] = "application/json";
  if (token) headers.Authorization = `Bearer ${token}`;

  let response: Response;
  try {
    response = await fetch(path, {
      method: options.method ?? "GET",
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: options.signal,
    });
  } catch (error) {
    if (options.signal?.aborted) throw error;
    throw new ApiError(0, "Bağlantı kurulamadı. İnternet bağlantınızı kontrol edin.");
  }

  const text = await response.text();
  let body: any = null;
  try {
    body = text ? JSON.parse(text) : null;
  } catch {
    // A proxy error page; handled by the status check below.
  }

  if (!response.ok) {
    // A rejected token (not a rejected password) means the session is over.
    if (response.status === 401 && token && !path.startsWith("/api/auth/login")) onUnauthorized();
    throw new ApiError(response.status, describe(response.status, body), body ?? {});
  }

  // The catalog service wraps results in { isSuccess, data }.
  return (body && typeof body === "object" && "isSuccess" in body ? body.data : body) as T;
}

export const api = {
  login: (email: string, password: string) =>
    request<AuthResult>("/api/auth/login", { method: "POST", body: { email, password } }),
  register: (email: string, displayName: string, password: string) =>
    request<AuthResult>("/api/auth/register", { method: "POST", body: { email, displayName, password } }),
  me: () => request<User>("/api/auth/me"),

  movies: (signal?: AbortSignal) => request<Movie[]>("/api/movies", { signal }),
  movie: (id: string, signal?: AbortSignal) => request<Movie>(`/api/movies/${id}`, { signal }),
  createMovie: (movie: NewMovie) => request<Movie>("/api/movies", { method: "POST", body: movie }),
  halls: (signal?: AbortSignal) => request<Hall[]>("/api/halls", { signal }),

  showtimes: (movieId?: string, signal?: AbortSignal) =>
    request<Showtime[]>(`/api/showtimes${movieId ? `?movieId=${movieId}` : ""}`, { signal }),
  showtime: (id: string, signal?: AbortSignal) =>
    request<ShowtimeDetail>(`/api/showtimes/${id}`, { signal }),
  createShowtime: (input: { movieId: string; hallId: string; startsAt: string; basePrice: number }) =>
    request<{ id: string }>("/api/showtimes", { method: "POST", body: input }),
  cancelShowtime: (id: string) => request<void>(`/api/showtimes/${id}`, { method: "DELETE" }),

  seatStates: (eventId: string, signal?: AbortSignal) =>
    request<SeatState[]>(`/api/reservations/events/${eventId}/seats`, { signal }),
  seatStreamUrl: (eventId: string) => `/api/reservations/events/${eventId}/stream`,
  createHold: (ticketIds: string[]) =>
    request<Hold>("/api/reservations", { method: "POST", body: { ticketIds } }),
  hold: (holdId: string, signal?: AbortSignal) => request<Hold>(`/api/reservations/${holdId}`, { signal }),
  /** Resolves to null when there is no unfinished selection (HTTP 204). */
  activeHold: (eventId: string, signal?: AbortSignal) =>
    request<Hold | null>(`/api/reservations/active?eventId=${eventId}`, { signal }),
  cancelHold: (holdId: string) => request<void>(`/api/reservations/${holdId}`, { method: "DELETE" }),

  createOrder: (holdId: string, paymentToken: string, idempotencyKey: string) =>
    request<Order>("/api/orders", {
      method: "POST",
      body: { holdId, paymentToken },
      headers: { "Idempotency-Key": idempotencyKey },
    }),
  order: (id: string, signal?: AbortSignal) => request<Order>(`/api/orders/${id}`, { signal }),
  orders: (signal?: AbortSignal) => request<Order[]>("/api/orders", { signal }),
};
