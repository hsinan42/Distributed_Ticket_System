import { useEffect, useMemo, type DependencyList } from "react";

/** For GPU resources created by hand: they are freed when replaced or unmounted. */
export function useDisposable<T extends { dispose(): void }>(create: () => T, deps: DependencyList): T {
  const value = useMemo(create, deps);
  useEffect(() => () => value.dispose(), [value]);
  return value;
}
