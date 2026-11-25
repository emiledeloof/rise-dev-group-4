// updateViaCache none, the browser always checks the server for a new version of the worker
// a file and not an inline script, the Content-Security-Policy only allows scripts from our own origin
if ('serviceWorker' in navigator) {
    // * a page controlled by an older worker reloads once the new one took over,
    // its styles and fonts may have been blocked by the old worker
    // a first visit has no controller yet, so it is never reloaded
    const hadController = !!navigator.serviceWorker.controller;
    let reloaded = false;
    navigator.serviceWorker.addEventListener('controllerchange', () => {
        if (!hadController || reloaded) return;
        reloaded = true;
        window.location.reload();
    });

    navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' });
}
