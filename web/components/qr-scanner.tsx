"use client";

import { useEffect, useRef, useState, type ChangeEvent } from "react";
import { verifyByQr, verifyByToken, type VerifyOutcome } from "@/lib/api";
import { refreshBoardKeys, type SavedKeys } from "@/lib/board-keys";
import { dhakaTime } from "@/lib/format";
import { keepPagesOffline } from "@/lib/offline-pages";
import { checkOnDevice, readQrText, type DeviceCheck } from "@/lib/qr-check";
import { readQr } from "@/lib/read-qr";
import { DeviceResultView, type NoServer } from "./device-result";
import { ResultSkeleton } from "./result-skeleton";
import { Line, Skeleton } from "./skeleton";
import { VerifyForms } from "./verify-forms";
import { VerifyResultView } from "./verify-result";

// Wireframe M3: one plain message for each way a QR can fail.
const PROBLEMS = {
  unread: "Could not read the QR. Hold steady, add light, try again.",
  foreign: "This QR is not from the Board's platform. Only the QR printed on a Dhaka Education Board certificate can be checked here.",
  damaged: "The QR is damaged or cut. Use manual entry.",
  "no-keys": "There is no internet, and the Board's keys are not saved on this device yet. Open this page once while online, then QR codes can be checked without internet.",
  "no-crypto": "This browser cannot check the signature without internet. Connect to the internet and try again.",
  "token-only": "This QR has no signed data, so it can only be checked online. Connect to the internet and try again.",
  "camera-blocked": "The camera is not allowed. Allow it in the browser settings, or read a photo of the QR instead.",
  "no-camera": "No camera could be started. Read a photo of the QR instead.",
};
type Problem = keyof typeof PROBLEMS;

type Reading =
  | { kind: "checking" }
  | { kind: "problem"; problem: Problem }
  | { kind: "server"; outcome: VerifyOutcome }
  | { kind: "device"; check: Exclude<DeviceCheck, string>; noServer: NoServer };

const SCAN_EVERY_MS = 300;

/** Checks the text of a QR: online by the API, otherwise on this device with the saved keys. */
async function check(text: string | undefined): Promise<Reading> {
  if (text === undefined) {
    return { kind: "problem", problem: "unread" };
  }
  const qr = readQrText(text);
  if (qr.kind === "foreign" || qr.kind === "damaged") {
    return { kind: "problem", problem: qr.kind };
  }
  const outcome = await (qr.kind === "token" ? verifyByToken(qr.token) : verifyByQr(qr.payload));
  if (outcome !== "offline" && outcome !== "failed") {
    return { kind: "server", outcome };
  }
  if (qr.kind === "token") {
    return { kind: "problem", problem: "token-only" };
  }
  const device = await checkOnDevice(qr.jws);
  if (device === "unreadable") {
    return { kind: "problem", problem: "damaged" };
  }
  return typeof device === "string" ? { kind: "problem", problem: device } : { kind: "device", check: device, noServer: outcome };
}

/** US-19, US-20 (wireframes M1 to M3): scan a certificate's QR with the camera or a photo, also without internet. */
export function QrScanner() {
  const [keys, setKeys] = useState<SavedKeys | null>();
  const [reading, setReading] = useState<Reading>();
  const [isCameraOn, setIsCameraOn] = useState(false);
  const video = useRef<HTMLVideoElement>(null);
  const stream = useRef<MediaStream>(null);
  const timer = useRef<number>(undefined);
  // Goes up with every step the person takes. What finishes after the next step is dropped.
  const step = useRef(0);

  useEffect(() => {
    keepPagesOffline();
    let isCurrent = true;
    void refreshBoardKeys().then((saved) => isCurrent && setKeys(saved));
    return () => {
      isCurrent = false;
      stopCamera();
    };
  }, []);

  const show = async (text: string | undefined) => {
    const mine = ++step.current;
    setReading({ kind: "checking" });
    const next = await check(text);
    if (mine === step.current) {
      setReading(next);
    }
  };

  function stopCamera() {
    step.current++;
    window.clearTimeout(timer.current);
    stream.current?.getTracks().forEach((track) => track.stop());
    stream.current = null;
    setIsCameraOn(false);
  }

  const startCamera = async () => {
    const mine = ++step.current;
    setReading(undefined);
    if (!navigator.mediaDevices?.getUserMedia) {
      setReading({ kind: "problem", problem: "no-camera" });
      return;
    }
    let camera: MediaStream;
    try {
      camera = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: "environment" } }, audio: false });
    } catch (error) {
      if (mine === step.current) {
        const isBlocked = error instanceof DOMException && error.name === "NotAllowedError";
        setReading({ kind: "problem", problem: isBlocked ? "camera-blocked" : "no-camera" });
      }
      return;
    }
    if (mine !== step.current) {
      camera.getTracks().forEach((track) => track.stop()); // the person left the page or chose a photo while it started
      return;
    }
    stream.current = camera;
    setIsCameraOn(true);
  };

  // Once the <video> is on the page: show the camera and look for a QR a few times a second.
  useEffect(() => {
    const element = video.current;
    if (!isCameraOn || !element || !stream.current) {
      return;
    }
    element.srcObject = stream.current;
    void element.play().catch(() => undefined);
    const mine = step.current;
    const look = async () => {
      const text = element.readyState >= 2 ? await readQr(element, false) : undefined;
      if (mine !== step.current) {
        return; // the camera was stopped while this picture was read
      }
      if (text === undefined) {
        timer.current = window.setTimeout(look, SCAN_EVERY_MS);
        return;
      }
      stopCamera();
      await show(text);
    };
    timer.current = window.setTimeout(look, SCAN_EVERY_MS);
    return () => window.clearTimeout(timer.current);
  }, [isCameraOn]);

  const readPhoto = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.currentTarget.files?.[0];
    event.currentTarget.value = ""; // the same photo can be chosen again
    if (!file) {
      return;
    }
    stopCamera();
    const mine = step.current;
    setReading({ kind: "checking" });
    let text: string | undefined;
    try {
      const picture = await createImageBitmap(file);
      text = await readQr(picture, true);
      picture.close();
    } catch {
      text = undefined; // not a picture the browser can open
    }
    if (mine === step.current) {
      await show(text);
    }
  };

  return (
    <div className="wrap max-w-[56rem] py-10 md:py-16">
      <h1 className="text-4xl md:text-5xl">Scan a certificate&apos;s QR code</h1>
      <p className="mt-4 max-w-2xl text-lg text-muted">
        Use the camera, or a photo of the QR. Online, the Board&apos;s server checks it. Without internet, this phone still checks the
        Board&apos;s signature, but it cannot know if the certificate was revoked.
      </p>
      <div className="mt-4 text-sm text-muted">
        {/* As many lines as the text that follows: the buttons below must not move under a thumb. */}
        {keys === undefined && (
          <>
            Getting the Board&apos;s keys…
            <Skeleton><Line className="h-5 w-full max-w-120" /><Line className="h-5 w-3/4 sm:hidden" /></Skeleton>
          </>
        )}
        {keys && `Board keys saved on this device · updated ${dhakaTime(keys.savedAt)} (Dhaka time). QR codes can be checked without internet.`}
        {keys === null && "No Board keys on this device yet. Open this page once while online to check QR codes without internet."}
      </div>

      <div className="mt-6 flex flex-wrap gap-3">
        {isCameraOn ? (
          <button type="button" onClick={stopCamera} className="button-outline">Stop the camera</button>
        ) : (
          <button type="button" onClick={startCamera} className="button">Scan with the camera</button>
        )}
        <label className="button-outline cursor-pointer focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-brand">
          Read a photo of the QR code
          <input type="file" accept="image/*" onChange={readPhoto} className="sr-only" />
        </label>
      </div>

      {isCameraOn && (
        <figure className="mt-6 max-w-md">
          <video ref={video} muted playsInline aria-label="Camera view" className="aspect-square w-full rounded-xl bg-ink object-cover" />
          <figcaption className="mt-2 text-muted">Point the camera at the QR code. Hold steady.</figcaption>
        </figure>
      )}

      <div aria-live="polite" className="mt-6">
        {reading?.kind === "checking" && <ResultSkeleton text="Checking the QR…" />}
        {reading?.kind === "problem" && (
          <p role="alert" className="rounded-xl border border-amber-400 bg-amber-50 p-5 text-amber-950">{PROBLEMS[reading.problem]}</p>
        )}
        {reading?.kind === "server" && <VerifyResultView outcome={reading.outcome} invalidHint="Check that the QR code is complete." />}
        {reading?.kind === "device" && <DeviceResultView check={reading.check} noServer={reading.noServer} />}
      </div>

      <section aria-labelledby="manual-heading" className="mt-12">
        <h2 id="manual-heading" className="text-2xl">Manual entry</h2>
        <p className="mt-2 mb-5 text-muted">When the QR cannot be read, type the details printed on the certificate. This check needs the internet.</p>
        <VerifyForms />
      </section>
    </div>
  );
}
