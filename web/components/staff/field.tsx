import { useEffect, type ReactNode } from "react";

/** A label, its input and the API's message about it. The input needs the same `id`. The first refused field gets the focus. */
export function Field({ id, label, errors, children }: { id: string; label: string; errors?: string[]; children: ReactNode }) {
  const messages = errors?.join(" ");

  useEffect(() => {
    const input = document.getElementById(id) as HTMLInputElement | null;
    if (messages && input && input.form?.querySelector("[aria-invalid=true]") === input) {
      input.focus();
    }
  }, [id, messages]);

  return (
    <div>
      <label htmlFor={id} className="font-medium">{label}</label>
      {children}
      {messages && <p id={`${id}-error`} className="mt-1 text-sm text-[#b42318]">{messages}</p>}
    </div>
  );
}

/** For the input itself: a screen reader reads the message together with the input. */
export const invalid = (id: string, errors?: string[]) => (errors ? { "aria-invalid": true, "aria-describedby": `${id}-error` } : {});
