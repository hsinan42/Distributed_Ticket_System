import { useCallback, useEffect, useState } from "react";
import { api } from "../api/client";
import type { SeatState, TakenStatus } from "../api/types";

const fallbackPollMs = 20_000;

/**
 * Live seat availability. Updates arrive over server-sent events; a full reload after every
 * (re)connect and a slow poll cover anything that was missed.
 */
export function useSeatStates(eventId: string) {
  const [taken, setTaken] = useState<ReadonlyMap<string, TakenStatus>>(new Map());
  const [live, setLive] = useState(false);

  const refresh = useCallback(
    async (signal?: AbortSignal) => {
      const states = await api.seatStates(eventId, signal);
      setTaken(new Map(states.map((x) => [x.ticketId, x.status as TakenStatus])));
    },
    [eventId],
  );

  useEffect(() => {
    const controller = new AbortController();
    const reload = () => refresh(controller.signal).catch(() => {});

    reload();
    const stream = new EventSource(api.seatStreamUrl(eventId));

    stream.addEventListener("ready", () => {
      setLive(true);
      reload();
    });
    stream.addEventListener("seats", (event) => {
      const changes = JSON.parse((event as MessageEvent).data) as SeatState[];
      setTaken((current) => {
        const next = new Map(current);
        for (const change of changes) {
          if (change.status === "available") next.delete(change.ticketId);
          else next.set(change.ticketId, change.status);
        }
        return next;
      });
    });
    stream.onerror = () => setLive(false);

    const poll = window.setInterval(reload, fallbackPollMs);

    return () => {
      controller.abort();
      stream.close();
      window.clearInterval(poll);
    };
  }, [eventId, refresh]);

  return { taken, live, refresh };
}
