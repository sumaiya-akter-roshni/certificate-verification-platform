/** Lets the scan page and QR links open without internet after one visit (public/sw.js). */
export function keepPagesOffline() {
  if ("serviceWorker" in navigator) {
    navigator.serviceWorker.register("/sw.js").catch((error: unknown) => {
      console.warn("The pages will not open without internet.", error); // the page itself works as before
    });
  }
}
