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
  const [ready, setReady] = useState(false);
  const [error, setError] = useState<Error>();

  const refresh = useCallback(
    async (signal?: AbortSignal) => {
      try {
        const states = await api.seatStates(eventId, signal);
        if (signal?.aborted) return;
        const unavailable = new Map<string, TakenStatus>();
        for (const state of states) {
          if (state.status !== "available") unavailable.set(state.ticketId, state.status);
        }
        setTaken(unavailable);
        setReady(true);
        setError(undefined);
      } catch (cause) {
        if (signal?.aborted) return;
        setError(cause as Error);
        throw cause;
      }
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

  return { taken, live, ready, error, refresh };
}
