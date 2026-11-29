import type { SeatType, TakenStatus } from "../api/types";

export const typeNames: Record<SeatType, string> = {
  Standard: "Standart",
  Vip: "VIP",
  Accessible: "Engelli erişimine uygun",
};

export const stateNames: Record<TakenStatus, string> = { held: "başkası tutuyor", sold: "satıldı" };
