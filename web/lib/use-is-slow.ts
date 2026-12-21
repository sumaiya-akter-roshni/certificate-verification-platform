import { useEffect, useState } from "react";

/** The text for a wait that takes long. The free host sleeps when nobody uses it and needs some seconds to start. */
export const WAKING_UP = "The server is waking up after a quiet time. This can take up to half a minute.";

/** True once a wait has taken longer than a moment. */
export function useIsSlow(isWaiting: boolean, afterMs = 5_000) {
  const [isSlow, setIsSlow] = useState(false);

  useEffect(() => {
    if (!isWaiting) {
      return;
    }
    const timer = setTimeout(() => setIsSlow(true), afterMs);
    return () => {
      clearTimeout(timer);
      setIsSlow(false);
    };
  }, [isWaiting, afterMs]);

  return isWaiting && isSlow;
}
