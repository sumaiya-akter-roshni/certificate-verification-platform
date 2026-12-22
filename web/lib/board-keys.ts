/**
 * The Board's public signing keys, kept on this device so a QR code can be checked without internet (US-19).
 * They are public (GET /.well-known/certificate-keys); only their x and y are needed to check a signature.
 */
export interface BoardKey {
  kid: string;
  x: string;
  y: string;
}

export interface SavedKeys {
  keys: BoardKey[];
  savedAt: string;
}

const STORE = "deb-board-keys";
const TIMEOUT_MS = 45_000; // the free host may need this long to wake up

const isText = (value: unknown): value is string => typeof value === "string" && value.length > 0;

function readKeys(body: unknown): BoardKey[] {
  const keys = (body as { keys?: unknown } | null)?.keys;
  if (!Array.isArray(keys)) {
    return [];
  }
  return keys
    .filter((key) => key?.kty === "EC" && key.crv === "P-256" && isText(key.kid) && isText(key.x) && isText(key.y))
    .map((key) => ({ kid: key.kid, x: key.x, y: key.y }));
}

/** The keys saved earlier on this device, or null. */
export function readSavedKeys(): SavedKeys | null {
  try {
    const saved = JSON.parse(localStorage.getItem(STORE) ?? "null") as Partial<SavedKeys> | null;
    const keys = readKeys(saved && { keys: (saved.keys ?? []).map((key) => ({ ...key, kty: "EC", crv: "P-256" })) });
    return keys.length > 0 && isText(saved?.savedAt) ? { keys, savedAt: saved.savedAt } : null;
  } catch {
    return null;
  }
}

/** Gets the keys from the server and saves them; without an answer, the keys saved earlier (or null). */
export async function refreshBoardKeys(): Promise<SavedKeys | null> {
  try {
    const response = await fetch("/.well-known/certificate-keys", { cache: "no-store", signal: AbortSignal.timeout(TIMEOUT_MS) });
    const keys = response.ok ? readKeys(await response.json()) : [];
    if (keys.length > 0) {
      const saved = { keys, savedAt: new Date().toISOString() };
      try {
        localStorage.setItem(STORE, JSON.stringify(saved));
      } catch {
        // Storage can be full or switched off; the keys still work while this page is open.
      }
      return saved;
    }
  } catch {
    // No internet: the keys saved earlier are used.
  }
  return readSavedKeys();
}
