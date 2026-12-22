import { readSavedKeys } from "./board-keys";

/**
 * Reads and checks what a certificate's QR holds without the server (docs/05_API_Design.md 4.2, US-19, US-20):
 * {site}/v/{token}#{compact JWS}, or the JWS alone. The JWS is ES256: header {"alg":"ES256","kid":…}, the payload
 * of section 4.1, and a 64-byte R‖S signature over "header.payload". The same steps as CertificateJws.Verify.
 */
export interface SignedCertificate {
  no: string;
  name: string;
  exam: string;
  year: number;
  grp: string;
  inst: string;
  gpa: string;
  iss: string;
}

export type QrText =
  | { kind: "signed"; payload: string; jws: string }
  | { kind: "token"; token: string }
  | { kind: "foreign" }
  | { kind: "damaged" };

interface ReadJws {
  kid: string;
  certificate: SignedCertificate;
  signingInput: string;
  signature: Uint8Array<ArrayBuffer>;
}

const MAX_QR_TEXT = 2048; // as the API: VerifyCertificateHandler.MaxQrTextLength
const LINK_PATH = /^\/v\/([A-Za-z0-9_-]+)\/?$/;
const SIGNATURE_LENGTH = 64;

/** What kind of QR this is, before anything is checked. */
export function readQrText(raw: string): QrText {
  const text = raw.trim();
  if (text.length === 0 || text.length > MAX_QR_TEXT) {
    return { kind: "foreign" };
  }
  if (text.startsWith("eyJ")) {
    return readJws(text) ? { kind: "signed", payload: text, jws: text } : { kind: "damaged" };
  }
  let url: URL;
  try {
    url = new URL(text);
  } catch {
    return { kind: "foreign" };
  }
  const path = LINK_PATH.exec(url.pathname);
  if (!/^https?:$/.test(url.protocol) || !path) {
    return { kind: "foreign" };
  }
  const jws = url.hash.slice(1);
  if (!jws) {
    return { kind: "token", token: path[1] ?? "" };
  }
  return readJws(jws) ? { kind: "signed", payload: text, jws } : { kind: "damaged" };
}

export type DeviceCheck =
  | { result: "Authentic" | "Tampered"; kid: string; certificate: SignedCertificate }
  | "unreadable"
  | "no-keys"
  | "no-crypto";

/** Checks the Board's signature with the keys saved on this device. It cannot know if the certificate was revoked. */
export async function checkOnDevice(jws: string): Promise<DeviceCheck> {
  const read = readJws(jws);
  if (!read) {
    return "unreadable";
  }
  const saved = readSavedKeys();
  if (!saved) {
    return "no-keys";
  }
  if (!globalThis.crypto?.subtle) {
    return "no-crypto"; // only on a page without https
  }
  const answer = (isValid: boolean) => ({ result: isValid ? "Authentic" : "Tampered", kid: read.kid, certificate: read.certificate }) as const;
  const key = saved.keys.find((candidate) => candidate.kid === read.kid);
  if (!key || read.signature.length !== SIGNATURE_LENGTH) {
    return answer(false);
  }
  try {
    const publicKey = await crypto.subtle.importKey("jwk", { kty: "EC", crv: "P-256", x: key.x, y: key.y }, { name: "ECDSA", namedCurve: "P-256" }, false, ["verify"]);
    const isValid = await crypto.subtle.verify({ name: "ECDSA", hash: "SHA-256" }, publicKey, read.signature, new TextEncoder().encode(read.signingInput));
    return answer(isValid);
  } catch {
    return answer(false);
  }
}

function readJws(compact: string): ReadJws | null {
  const parts = compact.split(".");
  if (parts.length !== 3) {
    return null;
  }
  const [headerBytes, payloadBytes, signature] = parts.map(decode);
  if (!headerBytes || !payloadBytes || !signature) {
    return null;
  }
  const header = readJson(headerBytes);
  const payload = readJson(payloadBytes);
  if (header?.alg !== "ES256" || typeof header.kid !== "string" || header.kid.length === 0 || payload?.v !== 1) {
    return null;
  }
  const texts = ["no", "name", "exam", "grp", "inst", "gpa", "iss", "pd"] as const;
  if (texts.some((name) => typeof payload[name] !== "string") || !Number.isInteger(payload.year)) {
    return null;
  }
  const certificate = Object.fromEntries([...texts, "year"].map((name) => [name, payload[name]])) as unknown as SignedCertificate;
  return { kid: header.kid, certificate, signingInput: `${parts[0]}.${parts[1]}`, signature };
}

function decode(part: string): Uint8Array<ArrayBuffer> | null {
  if (!/^[A-Za-z0-9_-]+$/.test(part) || part.length % 4 === 1) {
    return null;
  }
  try {
    const binary = atob(part.replaceAll("-", "+").replaceAll("_", "/").padEnd(Math.ceil(part.length / 4) * 4, "="));
    return Uint8Array.from(binary, (char) => char.charCodeAt(0));
  } catch {
    return null;
  }
}

function readJson(bytes: Uint8Array): Record<string, unknown> | null {
  try {
    const value: unknown = JSON.parse(new TextDecoder("utf-8", { fatal: true }).decode(bytes));
    return value !== null && typeof value === "object" && !Array.isArray(value) ? (value as Record<string, unknown>) : null;
  } catch {
    return null;
  }
}
