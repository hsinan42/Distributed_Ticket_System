// Showtimes are always shown in the cinema's local time, wherever the visitor is.
const timeZone = "Europe/Istanbul";

const money = new Intl.NumberFormat("tr-TR", { style: "currency", currency: "TRY", maximumFractionDigits: 2, minimumFractionDigits: 0 });
const clock = new Intl.DateTimeFormat("tr-TR", { hour: "2-digit", minute: "2-digit", timeZone });
const longDate = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "long", weekday: "long", timeZone });
const weekday = new Intl.DateTimeFormat("tr-TR", { weekday: "short", timeZone });
const dayMonth = new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "short", timeZone });
const dayKeyFormat = new Intl.DateTimeFormat("en-CA", { year: "numeric", month: "2-digit", day: "2-digit", timeZone });

export const formatMoney = (value: number) => money.format(value);
export const formatTime = (iso: string) => clock.format(new Date(iso));
export const formatDate = (iso: string) => longDate.format(new Date(iso));
export const dayKey = (value: string | Date) => dayKeyFormat.format(new Date(value));

export function dayLabel(iso: string): { top: string; day: string; month: string } {
  const date = new Date(iso);
  const key = dayKey(date);
  const today = dayKey(new Date());
  const tomorrow = dayKey(new Date(Date.now() + 86_400_000));

  const top = key === today ? "Bugün" : key === tomorrow ? "Yarın" : weekday.format(date);
  const parts = dayMonth.formatToParts(date);
  return {
    top,
    day: parts.find((part) => part.type === "day")?.value ?? "",
    month: parts.find((part) => part.type === "month")?.value ?? "",
  };
}

export function formatDuration(minutes: number) {
  const hours = Math.floor(minutes / 60);
  return hours ? `${hours} sa ${minutes % 60} dk` : `${minutes} dk`;
}
