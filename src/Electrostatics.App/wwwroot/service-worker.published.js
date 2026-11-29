self.importScripts("./service-worker-assets.js");

const base = new URL(self.registration.scope);
const prefix = `electrostatics-${encodeURIComponent(base.pathname)}-`;
const cacheName = prefix + self.assetsManifest.version;
const accepted = /\.(css|dat|dll|html|ico|js|json|png|svg|wasm|webmanifest|woff2)$/i;
const assets = self.assetsManifest.assets.filter(asset => accepted.test(asset.url) &&
    !/^service-worker(?:-assets)?\.js$/.test(asset.url));
const urls = new Set(assets.map(asset => new URL(asset.url, base).href));
const shell = new URL("index.html", base).href;

self.addEventListener("install", event => {
    event.waitUntil((async () => {
        const cache = await caches.open(cacheName);
        await cache.addAll(assets.map(asset => new Request(new URL(asset.url, base), {
            integrity: asset.hash,
            cache: "reload"
        })));
    })());
});

self.addEventListener("activate", event => {
    event.waitUntil((async () => {
        const previous = (await caches.keys()).filter(key => key.startsWith(prefix) && key !== cacheName);
        // Keep the most recent prior release for fingerprinted resources requested by existing tabs.
        await Promise.all(previous.slice(0, -1).map(key => caches.delete(key)));
        await self.clients.claim();
    })());
});

self.addEventListener("message", event => {
    if (event.data?.type === "activate") event.waitUntil(self.skipWaiting());
    if (event.data?.type === "offline-status" && event.ports[0]) {
        event.waitUntil((async () => {
            const cache = await caches.open(cacheName);
            event.ports[0].postMessage({ offline: urls.has(shell) && Boolean(await cache.match(shell)) });
        })());
    }
});

self.addEventListener("fetch", event => {
    const request = event.request;
    if (request.method !== "GET" || !request.url.startsWith(base.href)) return;
    event.respondWith((async () => {
        const cache = await caches.open(cacheName);
        const target = request.mode === "navigate" && !urls.has(request.url) ? shell : request;
        const cached = await cache.match(target);
        if (cached) return cached;
        if (request.url.startsWith(new URL("_framework/", base).href)) {
            const previous = (await caches.keys()).filter(key => key.startsWith(prefix) && key !== cacheName);
            for (const name of previous.reverse()) {
                const retained = await (await caches.open(name)).match(request);
                if (retained) return retained;
            }
        }
        return fetch(request);
    })());
});
