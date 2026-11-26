import { useMemo, useState } from "react";
import type { Showtime } from "../api/types";
import { dayKey } from "./format";

/** Groups showtimes by day and tracks the selected day. */
export function useDays(showtimes: Showtime[] | undefined) {
  const [chosen, setChosen] = useState<string>();

  const days = useMemo(() => {
    const result = new Map<string, Showtime[]>();
    for (const showtime of showtimes ?? []) {
      const key = dayKey(showtime.startsAt);
      result.set(key, [...(result.get(key) ?? []), showtime]);
    }
    return [...result].slice(0, 7).map(([key, items]) => ({ key, items, sample: items[0].startsAt }));
  }, [showtimes]);

  const current = days.find((day) => day.key === chosen) ?? days[0];

  return { days, selected: current?.key ?? "", select: setChosen, showtimes: current?.items ?? [] };
}
