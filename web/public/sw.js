// The site's service worker (US-19): after one visit online, the scan page (/scan/) and the page of a QR link (/v/)
// open without internet. It keeps only those two pages and the files they load. API answers are never kept.
const CACHE = "deb-offline-1";
const PAGES = ["/scan/", "/v/"];
const ASSET = /(?:href|src)="(\/_next\/static\/[^"?#]+)"/g;

const assetsOf = (html) => new Set(Array.from(html.matchAll(ASSET), (match) => match[1]));

/** Keeps a page with every file it loads; the files first, so a kept page never misses one. */
async function keep(page, response) {
  const cache = await caches.open(CACHE);
  for (const asset of assetsOf(await response.clone().text())) {
    if (!(await cache.match(asset))) {
      await cache.add(asset);
    }
  }
  await cache.put(page, response);
  // Files of an older build that no kept page loads any more.
  const used = new Set();
  for (const kept of PAGES) {
    const hit = await cache.match(kept);
    for (const asset of hit ? assetsOf(await hit.text()) : []) {
      used.add(asset);
    }
  }
  for (const request of await cache.keys()) {
    const path = new URL(request.url).pathname;
    if (path.startsWith("/_next/static/") && !used.has(path)) {
      await cache.delete(request);
    }
  }
}

self.addEventListener("install", (event) => {
  event.waitUntil(
    (async () => {
      for (const page of PAGES) {
        const response = await fetch(page, { cache: "no-cache" });
        if (response.ok) {
          await keep(page, response);
        }
      }
      await self.skipWaiting();
    })(),
  );
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    (async () => {
      for (const name of await caches.keys()) {
        if (name !== CACHE) {
          await caches.delete(name);
        }
      }
      await self.clients.claim();
    })(),
  );
});

self.addEventListener("fetch", (event) => {
  const { request } = event;
  const url = new URL(request.url);
  if (request.method !== "GET" || url.origin !== self.location.origin) {
    return; // the browser handles it as if there were no worker
  }
  if (url.pathname.startsWith("/_next/static/")) {
    // Built files have the hash of their content in their name, so a kept copy is always right.
    event.respondWith(caches.match(request).then((hit) => hit ?? fetch(request)));
    return;
  }
  const page = request.mode !== "navigate" ? undefined : url.pathname === "/scan/" ? "/scan/" : /^\/v\/[^/]*\/?$/.test(url.pathname) ? "/v/" : undefined;
  if (page) {
    // Online the newest page, and it is kept again; offline the kept one.
    event.respondWith(
      fetch(request).then(
        (response) => {
          if (response.ok) {
            event.waitUntil(keep(page, response.clone()).catch(() => undefined));
          }
          return response;
        },
        async () => (await caches.match(page)) ?? Response.error(),
      ),
    );
  }
});
