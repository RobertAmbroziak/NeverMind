import { useCallback, useEffect, useState } from "react";
import { errorMessage } from "./errors";

export interface Load<T> {
  /** Last successful result. Kept while reloading and after a failed reload. */
  data: T | undefined;
  error: string | null;
  loading: boolean;
  reload: () => void;
}

/**
 * Runs `loader` on mount, whenever one of `deps` changes, when the user returns to the app and after an action
 * on a notification. Stale responses are ignored. `deps` must list everything the loader reads.
 */
export function useLoad<T>(loader: () => Promise<T>, deps: readonly unknown[]): Load<T> {
  const [state, setState] = useState<Omit<Load<T>, "reload">>({ data: undefined, error: null, loading: true });
  const [tick, setTick] = useState(0);
  const reload = useCallback(() => setTick((t) => t + 1), []);

  useEffect(() => {
    let active = true;
    setState((prev) => ({ ...prev, error: null, loading: true }));
    loader().then(
      (data) => active && setState({ data, error: null, loading: false }),
      (err: unknown) => active && setState((prev) => ({ data: prev.data, error: errorMessage(err), loading: false })),
    );
    return () => {
      active = false;
    };
    // The caller lists every value the loader reads in `deps` (the loader itself is not a dependency).
  }, [tick, ...deps]);

  useEffect(() => {
    const onVisible = () => {
      if (document.visibilityState === "visible") reload();
    };
    document.addEventListener("visibilitychange", onVisible);
    navigator.serviceWorker?.addEventListener("message", reload);
    return () => {
      document.removeEventListener("visibilitychange", onVisible);
      navigator.serviceWorker?.removeEventListener("message", reload);
    };
  }, [reload]);

  return { ...state, reload };
}
