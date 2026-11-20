// In development, always fetch from the network and do not enable offline support.
// This is because caching would make development more difficult (changes would not
// be reflected on the first load after each change).
// The published version is service-worker.published.js, see the ServiceWorker item in Rise.Client.csproj
self.addEventListener('fetch', () => { });
