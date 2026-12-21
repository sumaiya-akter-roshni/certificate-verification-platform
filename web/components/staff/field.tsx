import type { ReactNode } from "react";

/** A label, its input and the API's message about it. The input needs the same `id`. */
export function Field({ id, label, errors, children }: { id: string; label: string; errors?: string[]; children: ReactNode }) {
  return (
    <div>
      <label htmlFor={id} className="font-medium">{label}</label>
      {children}
      {errors?.map((message) => (
        <p key={message} id={`${id}-error`} className="mt-1 text-sm text-[#b42318]">{message}</p>
      ))}
    </div>
  );
}

/** For the input itself: a screen reader reads the message together with the input. */
export const invalid = (id: string, errors?: string[]) => (errors ? { "aria-invalid": true, "aria-describedby": `${id}-error` } : {});
