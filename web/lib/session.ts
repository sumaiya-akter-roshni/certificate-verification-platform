import { noAnswer, readProblem, type Problem } from "./problem";

/**
 * The staff session in this browser tab. The access token (15 minutes) is only in memory, never in storage.
 * The refresh token is in a cookie that scripts cannot read; it gives a new access token after a reload.
 */

const AUTH = "/api/v1/auth";
const REFRESH_LOCK = "certverify-refresh";
const RENEW_BEFORE_MS = 60_000;

let accessToken = "";
let expiresAt = 0;

const signOuts = typeof window === "undefined" ? null : new BroadcastChannel("certverify-sign-out");

/** The session is over: the staff member has to sign in again. */
export class SignedOutError extends Error {}

/** The API could not answer now. The session itself may still be good. */
export class UnavailableError extends Error {}

interface Tokens {
  accessToken: string;
  expiresIn: number;
}

export type StepResult<T> = { ok: true; value: T } | { ok: false; problem: Problem };

export type LoginStep = { kind: "code" | "setup"; token: string };

export async function login(email: string, password: string): Promise<StepResult<LoginStep>> {
  const step = await post<{ requiresTwoFactor: boolean; challengeToken?: string; setupToken?: string }>("/login", { email, password });
  if (!step.ok) {
    return step;
  }
  const { requiresTwoFactor, challengeToken, setupToken } = step.value;
  return { ok: true, value: { kind: requiresTwoFactor ? "code" : "setup", token: (requiresTwoFactor ? challengeToken : setupToken) ?? "" } };
}

export const getAuthenticatorSetup = (setupToken: string) =>
  post<{ sharedKey: string; authenticatorUri: string }>("/2fa/setup", { setupToken });

/** An invited person sets the first password. After that they sign in like everybody else. */
export const acceptInvite = (token: string, password: string) => post<null>("/invite/accept", { token, password });

/** The second step. After it the staff member is signed in. */
export async function confirmCode({ kind, token }: LoginStep, code: string): Promise<StepResult<null>> {
  const result = await (kind === "code"
    ? post<Tokens>("/2fa", { challengeToken: token, code })
    : post<Tokens>("/2fa/enable", { setupToken: token, code }));
  if (!result.ok) {
    return result;
  }
  keep(result.value);
  return { ok: true, value: null };
}

export async function signOut() {
  forget();
  // The lock: a renewal in another tab must not set a new cookie after this.
  await navigator.locks.request(REFRESH_LOCK, () => fetch(`${AUTH}/logout`, { method: "POST", keepalive: true })).catch(() => undefined);
  signOuts?.postMessage("signed out");
}

/** Calls back when another tab signs out. Returns the function that stops listening. */
export function onSignOutElsewhere(callback: () => void) {
  const listener = () => {
    forget();
    callback();
  };
  signOuts?.addEventListener("message", listener);
  return () => signOuts?.removeEventListener("message", listener);
}

/** A call to the API as the signed-in staff member. */
export async function staffFetch(path: string, init: RequestInit = {}): Promise<Response> {
  if (Date.now() > expiresAt - RENEW_BEFORE_MS) {
    await renew(accessToken);
  }
  const token = accessToken;
  const response = await send(path, init, token);
  if (response.status !== 401) {
    return response;
  }
  // Refused although it is not old, for example because the signing key changed. A new token decides.
  await renew(token);
  const second = await send(path, init, accessToken);
  if (second.status === 401) {
    forget();
    throw new SignedOutError();
  }
  return second;
}

async function send(path: string, init: RequestInit, token: string) {
  try {
    return await fetch(`/api/v1${path}`, { ...init, headers: { ...init.headers, Authorization: `Bearer ${token}` }, cache: "no-store" });
  } catch (error) {
    throw new UnavailableError("The API could not be reached.", { cause: error });
  }
}

/**
 * Gets a new access token. A refresh token works only once, and using one twice ends every session of the
 * account. So one tab renews at a time, and "keepalive" lets the new cookie arrive even when the page is left.
 */
async function renew(oldToken: string) {
  await navigator.locks.request(REFRESH_LOCK, async () => {
    if (accessToken !== oldToken) {
      return; // Another call of this tab renewed it while this one waited.
    }
    let response: Response;
    try {
      response = await fetch(`${AUTH}/refresh`, { method: "POST", keepalive: true });
    } catch (error) {
      throw new UnavailableError("The API could not be reached.", { cause: error });
    }
    if (response.status === 401) {
      forget();
      throw new SignedOutError();
    }
    if (!response.ok) {
      throw new UnavailableError(`The API answered ${response.status}.`);
    }
    keep((await response.json()) as Tokens);
  });
}

function keep(tokens: Tokens) {
  accessToken = tokens.accessToken;
  expiresAt = Date.now() + tokens.expiresIn * 1000;
}

function forget() {
  accessToken = "";
  expiresAt = 0;
}

async function post<T>(path: string, body: object): Promise<StepResult<T>> {
  try {
    const response = await fetch(AUTH + path, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
      cache: "no-store",
    });
    return response.ok ? { ok: true, value: (response.status === 204 ? null : await response.json()) as T } : { ok: false, problem: await readProblem(response) };
  } catch {
    return { ok: false, problem: noAnswer };
  }
}

/**
 * The page to open after login. Only a staff page of this site, so a link cannot send the user to another
 * site. Browsers drop control characters, so the address is read the way the browser reads it.
 */
export function safeReturnUrl(url: string | null): string {
  const home = "/staff/";
  if (!url) {
    return home;
  }
  try {
    const target = new URL(url, window.location.origin);
    const isStaffPage = target.origin === window.location.origin && target.pathname.startsWith(home) && !target.pathname.startsWith("/staff/login");
    return isStaffPage ? target.pathname + target.search : home;
  } catch {
    return home;
  }
}
