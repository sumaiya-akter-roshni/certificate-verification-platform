"use client";

import { useState } from "react";
import { getPdf, getQrImage, type Result } from "@/lib/staff-api";
import { useLoad } from "@/lib/use-load";
import { Message } from "./message";

const PREVIEW_PIXELS = 300;
const DOWNLOAD_PIXELS = 1000;

/** The QR and the PDF. They need the access token, so they are fetched and not linked. */
export function StudentFiles({ id, certificateNo }: { id: string; certificateNo: string }) {
  const { data: preview } = useLoad(id, () => loadPreview(id));
  const [error, setError] = useState("");
  const [isBusy, setIsBusy] = useState(false);

  const download = async (file: Promise<Result<Blob>>, name: string) => {
    setIsBusy(true);
    setError("");
    const result = await file;
    setIsBusy(false);
    if (result.ok) {
      saveFile(result.value, name);
    } else {
      setError(result.problem.message);
    }
  };

  return (
    <section aria-labelledby="files-heading" className="mb-6 flex max-w-4xl flex-wrap items-center gap-6 rounded-xl border border-slate-300 p-4">
      {preview && <img src={preview} width={160} height={160} alt={`QR code of certificate ${certificateNo}`} />}
      <div className="flex-1 basis-64">
        <h2 id="files-heading" className="text-lg font-semibold">For the student</h2>
        <p className="mt-1 mb-3 text-muted">The QR opens the public verify page and carries the Board&apos;s signature for offline checks.</p>
        {error && <Message kind="error">{error}</Message>}
        <div className="flex flex-wrap gap-2">
          <button type="button" disabled={isBusy} onClick={() => void download(getPdf(id), `${certificateNo}.pdf`)} className="button">Download PDF</button>
          <button type="button" disabled={isBusy} onClick={() => void download(getQrImage(id, DOWNLOAD_PIXELS), `${certificateNo}-qr.png`)} className="button-outline">Download QR (PNG)</button>
        </div>
      </div>
    </section>
  );
}

/** As a data: address, because the site's Content-Security-Policy does not allow blob: pictures. */
async function loadPreview(id: string): Promise<Result<string>> {
  const image = await getQrImage(id, PREVIEW_PIXELS);
  if (!image.ok) {
    return image;
  }
  return new Promise((resolve, fail) => {
    const reader = new FileReader();
    reader.onload = () => resolve({ ok: true, value: String(reader.result) });
    reader.onerror = () => fail(reader.error);
    reader.readAsDataURL(image.value);
  });
}

function saveFile(file: Blob, name: string) {
  const url = URL.createObjectURL(file);
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  link.click();
  // Not at once: the browser may still be reading it.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
