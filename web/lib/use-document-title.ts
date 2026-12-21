import { useEffect } from "react";

/**
 * Sets the title of the browser tab. Next.js puts its own title into the head while the page starts, on a slow
 * computer after this one, so the title is set again whenever the head changes.
 */
export function useDocumentTitle(title: string | undefined) {
  useEffect(() => {
    if (!title) {
      return;
    }
    const apply = () => {
      if (document.title !== title) {
        document.title = title;
      }
    };
    apply();
    const observer = new MutationObserver(apply);
    observer.observe(document.head, { childList: true, subtree: true, characterData: true });
    return () => observer.disconnect();
  }, [title]);
}
