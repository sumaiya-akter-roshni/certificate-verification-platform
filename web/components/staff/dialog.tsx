"use client";

import { useEffect, useId, useRef, type ReactNode } from "react";

interface Props {
  title: string;
  onClose: () => void;
  /** While something is being saved, Escape does not close it. */
  isBusy?: boolean;
  /** `close` also gives the focus back to the button that opened the dialog. */
  children: (close: () => void) => ReactNode;
}

/** A modal dialog of the browser: it keeps the keyboard inside, closes with Escape and gives the focus back. */
export function Dialog({ title, onClose, isBusy = false, children }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const isDone = useRef(false);
  const headingId = useId();

  useEffect(() => {
    if (!dialog.current?.open) {
      dialog.current?.showModal();
    }
  }, []);

  return (
    <dialog
      ref={dialog}
      aria-labelledby={headingId}
      // Browsers let a second Escape through. The answer that is on its way must have a place to go.
      // `isDone`: Firefox and Safari send this event before React knows that nothing is busy any more.
      onClose={() => (isBusy && !isDone.current ? dialog.current?.showModal() : onClose())}
      onCancel={(event) => isBusy && event.preventDefault()}
      className="m-auto w-[min(34rem,calc(100vw-2rem))] rounded-xl p-6 shadow-2xl backdrop:bg-slate-900/50"
    >
      <h2 id={headingId} className="mb-3 text-xl font-semibold">{title}</h2>
      {children(() => {
        isDone.current = true;
        dialog.current?.close();
      })}
    </dialog>
  );
}
