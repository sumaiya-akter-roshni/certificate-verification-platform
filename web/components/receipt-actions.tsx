"use client";

import { useState } from "react";
import type { VerifyAnswer } from "@/lib/api";
import { dhakaTime } from "@/lib/format";

/**
 * US-21: keep proof of a check. The browser's print dialog prints the result or saves it as a PDF; sharing uses the
 * share sheet where there is one and copies the text otherwise. The proof itself is checking again, so the text says where.
 */
export function ReceiptActions({ answer, certificateNo }: { answer: VerifyAnswer; certificateNo: string }) {
  const [news, setNews] = useState("");

  const share = async () => {
    // A QR link can be checked again as it is; typed details are typed again on the home page.
    const url = location.pathname.startsWith("/v/") ? location.href : `${location.origin}/`;
    const title = `${answer.result}: ${certificateNo}`;
    const text = `${answer.result}: certificate ${certificateNo} of Dhaka Education Board, checked at ${dhakaTime(answer.checkedAt)} (Dhaka time). Check it again at`;
    setNews("");
    if (typeof navigator.share === "function") {
      try {
        await navigator.share({ title, text, url });
        return;
      } catch (error) {
        if (error instanceof DOMException && error.name === "AbortError") {
          return; // closed by the verifier
        }
      }
    }
    try {
      await navigator.clipboard.writeText(`${text} ${url}`);
      setNews("The result was copied. Paste it where you want to keep it.");
    } catch {
      setNews("This browser did not let the page copy the result. Print it or save it as a PDF instead.");
    }
  };

  return (
    <div className="no-print border-t border-line px-6 py-4 sm:px-8">
      <div className="flex flex-wrap gap-3">
        <button type="button" onClick={() => window.print()} className="button">Print or save as PDF</button>
        <button type="button" onClick={share} className="button-outline">Share result</button>
      </div>
      <p role="status" className="text-sm text-muted not-empty:mt-2">{news}</p>
    </div>
  );
}
