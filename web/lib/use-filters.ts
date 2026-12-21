import { useRouter, useSearchParams } from "next/navigation";
import { useLayoutEffect, useRef, type FormEvent } from "react";

/**
 * A filter form whose values stand in the address, so Back and bookmarks work. `names` are the fields of the form.
 * `isReady`: false until the options of its dropdowns are there, because a dropdown cannot show a value it does not have.
 */
export function useFilters(names: readonly string[], isReady = true) {
  const query = useSearchParams();
  const router = useRouter();
  const form = useRef<HTMLFormElement>(null);
  const filters = pick(names, (name) => query.get(name));
  const text = filters.toString();

  // The form shows what the address says, also after Back or Clear. `names` is a constant of the page.
  // Before the page is painted: an effect that runs later would wipe what somebody already typed.
  useLayoutEffect(() => fill(form.current, names, text), [text]);

  // New options throw away the choice of a dropdown. The text fields stay: somebody may be typing already.
  useLayoutEffect(() => fill(form.current, names, text, HTMLSelectElement), [isReady]);

  /** `pathOf` gives the address for the new filters. `reload` runs when they did not change, because then the address does not either. */
  const submit = (pathOf: (filters: URLSearchParams) => string, reload: () => void) => (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    const next = pick(names, (name) => String(values.get(name) ?? ""));
    if (next.toString() === text && !query.get("page")) {
      reload();
    } else {
      router.push(pathOf(next));
    }
  };

  return { form, filters, submit };
}

function fill(form: HTMLFormElement | null, names: readonly string[], text: string, only: typeof HTMLElement = HTMLElement) {
  const active = new URLSearchParams(text);
  for (const name of names) {
    const input = form?.elements.namedItem(name);
    if (input instanceof only) {
      (input as HTMLInputElement).value = active.get(name) ?? "";
    }
  }
}

/** The filters that have a value. */
const pick = (names: readonly string[], value: (name: string) => string | null) =>
  new URLSearchParams(names.map((name) => [name, value(name)?.trim() ?? ""]).filter(([, text]) => text));

/** An address with a query, or without one when there is nothing to ask. */
export const withQuery = (path: string, query: URLSearchParams) => (query.size > 0 ? `${path}?${query}` : path);
