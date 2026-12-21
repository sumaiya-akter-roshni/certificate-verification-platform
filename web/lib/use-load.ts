import { useCallback, useEffect, useState } from "react";
import type { Problem } from "./problem";
import type { Result } from "./staff-api";

interface Loaded<T> {
  key: string;
  data?: T;
  problem?: Problem;
}

/**
 * Loads when the page opens and when `key` changes. `reload` keeps the old data on the page until the new data is there,
 * also when that fails: then there are `data` and `problem`, so what was just done does not disappear.
 */
export function useLoad<T>(key: string, load: () => Promise<Result<T>>) {
  const [loaded, setLoaded] = useState<Loaded<T>>();
  const [round, setRound] = useState(0);

  useEffect(() => {
    let isCurrent = true;
    void load().then((result) => {
      if (isCurrent) {
        setLoaded((old) => (result.ok ? { key, data: result.value } : { key, data: old?.key === key ? old.data : undefined, problem: result.problem }));
      }
    });
    return () => {
      isCurrent = false;
    };
    // `load` is a new function at every render; `key` says when it really changes.
  }, [key, round]);

  const reload = useCallback(() => {
    setLoaded((old) => (old?.data === undefined ? undefined : old)); // nothing to keep: say "Loading…"
    setRound((n) => n + 1);
  }, []);
  const current = loaded?.key === key ? loaded : undefined;
  return { data: current?.data, problem: current?.problem, reload };
}
