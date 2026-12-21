import { useSyncExternalStore } from "react";

const never = () => () => undefined;

/**
 * False in the built page, true when React runs it. A form of a built page needs this: a click before
 * React is ready makes the browser send the form itself, and that can put a password in the address.
 */
export const useIsReady = () => useSyncExternalStore(never, () => true, () => false);
