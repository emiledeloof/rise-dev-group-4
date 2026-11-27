// Caution! Be sure you understand the caveats before publishing an application with
// offline support. See https://aka.ms/blazor-offline-considerations
// Based on the service worker of the Blazor PWA template.

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall(event)));
self.addEventListener('activate', event => event.waitUntil(onActivate(event)));
self.addEventListener('fetch', event => {
    // ! requests to other origins are left to the browser (fonts, Bulma and Font Awesome are self-hosted in lib/),
    // a fetch from the worker is checked against the worker's CSP (connect-src 'self') and blocked
    if (new URL(event.request.url).origin !== self.origin) return;
    event.respondWith(onFetch(event));
});

// one cache per published version, the version comes from service-worker-assets.js
const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;

// the app shell: the framework, the client dll's, the styles, the translations and the icons
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff2?$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
const offlineAssetsExclude = [/^service-worker\.js$/];

// ! the api and the server pages are never answered with index.html, they must always reach the server
// prices, availability and bookings change all the time, so they are never cached either
const serverOnlyPaths = ['/api/', '/swagger'];

// Replace with your base path if you are hosting on a subfolder. Ensure there is a trailing '/'.
const base = "/";
const baseUrl = new URL(base, self.origin);
const manifestUrlList = self.assetsManifest.assets.map(asset => new URL(asset.url, baseUrl).href);

async function onInstall(event) {
    console.info('Service worker: Install');

    // Fetch and cache all matching items from the assets manifest
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' }));
    await caches.open(cacheName).then(cache => cache.addAll(assetsRequests));

    // ! a new version takes over right away, otherwise it waits until every tab of the site is closed
    // and an old, broken worker keeps answering the requests (a reload is not enough)
    await self.skipWaiting();
}

async function onActivate(event) {
    console.info('Service worker: Activate');

    // Delete unused caches, so an old version of the app is never served after an update
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));

    // the open tabs are taken over too, not only the ones opened after the activation
    await self.clients.claim();
}

async function onFetch(event) {
    const url = new URL(event.request.url);
    if (event.request.method !== 'GET' || serverOnlyPaths.some(path => url.pathname.startsWith(path))) {
        return fetch(event.request);
    }

    let cachedResponse = null;

    // For all navigation requests, try to serve index.html from cache,
    // unless that request is for an offline resource.
    const shouldServeIndexHtml = event.request.mode === 'navigate'
        && !manifestUrlList.some(url => url === event.request.url);

    const request = shouldServeIndexHtml ? 'index.html' : event.request;
    const cache = await caches.open(cacheName);
    // ! the translations are asked with ?hash=... while the cache holds them without it,
    // the cache belongs to one version so ignoring the hash cannot serve an old text
    const ignoreSearch = url.pathname.startsWith('/_content/i18ntext/');
    cachedResponse = await cache.match(request, { ignoreSearch });

    return cachedResponse || fetch(event.request);
}
