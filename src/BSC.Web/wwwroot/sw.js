/* BSC Enterprise service worker — offline shell + page fallback.
   Static shell: cache-first. Pages/API: network-first with offline fallback. */
const SHELL_CACHE = "bsc-shell-v1";
const PAGES_CACHE = "bsc-pages-v1";
const SHELL_ASSETS = [
  "/offline.html",
  "/manifest.webmanifest",
  "/icons/bsc-icon.svg",
  "/css/site.css"
];

self.addEventListener("install", (event) => {
  event.waitUntil(caches.open(SHELL_CACHE).then((cache) => cache.addAll(SHELL_ASSETS)).then(() => self.skipWaiting()));
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((k) => k !== SHELL_CACHE && k !== PAGES_CACHE).map((k) => caches.delete(k)))
    ).then(() => self.clients.claim())
  );
});

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") return; // mutations are queued by the app script, never cached

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  if (url.pathname.startsWith("/hubs/")) return; // SignalR must stay live

  // Static assets: cache-first
  if (url.pathname.startsWith("/css/") || url.pathname.startsWith("/js/") ||
      url.pathname.startsWith("/lib/") || url.pathname.startsWith("/icons/") ||
      url.pathname === "/manifest.webmanifest") {
    event.respondWith(
      caches.open(SHELL_CACHE).then(async (cache) => {
        const cached = await cache.match(request);
        const fetchAndCache = fetch(request).then((response) => {
          if (response.ok) cache.put(request, response.clone());
          return response;
        }).catch(() => cached);
        return cached || fetchAndCache;
      })
    );
    return;
  }

  // Pages: network-first with offline fallback
  if (request.headers.get("accept")?.includes("text/html")) {
    event.respondWith(
      fetch(request).then((response) => {
        caches.open(PAGES_CACHE).then((cache) => cache.put(request, response.clone()));
        return response;
      }).catch(async () =>
        (await caches.open(PAGES_CACHE).then((c) => c.match(request)))
        || caches.open(SHELL_CACHE).then((c) => c.match("/offline.html")).then((m) => m || Response.error())
      )
    );
  }
});

// Allow the app to trigger background flushing of the offline queue.
self.addEventListener("message", (event) => {
  if (event.data === "bsc:sync") {
    self.clients.matchAll().then((clients) => clients.forEach((c) => c.postMessage("bsc:do-sync")));
  }
});
