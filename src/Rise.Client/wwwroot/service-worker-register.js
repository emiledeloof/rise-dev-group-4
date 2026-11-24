// updateViaCache none, the browser always checks the server for a new version of the worker
// a file and not an inline script, the Content-Security-Policy only allows scripts from our own origin
if ('serviceWorker' in navigator) {
    navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' });
}
