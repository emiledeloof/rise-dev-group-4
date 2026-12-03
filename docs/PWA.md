# Progressive Web App (PWA)

The site can be installed on a phone or a computer like an app, and it still opens when the network is gone. This page explains what a PWA is, how it is set up in Rise and how to test it.

| Section | What you will find |
| --- | --- |
| [1. What a PWA is](#1-what-a-pwa-is) | The concept, with no code |
| [2. The pieces in Rise](#2-the-pieces-in-rise) | Which file does what |
| [3. How a page loads](#3-how-a-page-loads) | Online, offline and what is cached |
| [4. Offline API calls](#4-offline-api-calls) | Why pages show an error instead of crashing |
| [5. Updates](#5-updates) | How a new version reaches the guest |
| [6. Test it](#6-test-it) | Install the app and go offline |
| [7. Rules for developers](#7-rules-for-developers) | What to keep in mind when adding a feature |
| [8. Why Rise is not offline first](#8-why-rise-is-not-offline-first) | The offline first idea and why we left it out |

---

## 1. What a PWA is

A **Progressive Web App** is a normal website that the browser can treat like an installed app. It needs three things:

| Piece | Role | In Rise |
| --- | --- | --- |
| **HTTPS** | The browser only allows the rest on a secure origin (`localhost` also counts) | The production server |
| **Web app manifest** | A JSON file that describes the app: name, icons, colours, how it opens | `wwwroot/manifest.webmanifest` |
| **Service worker** | A small script that sits between the page and the network and can answer from a cache | `wwwroot/service-worker.published.js` |

What the guest gets:

- **Install**: an icon on the home screen or desktop. The site opens in its own window, without the browser's address bar (`"display": "standalone"`).
- **Offline start**: the app itself (the Blazor framework, our DLLs, styles, translations and images) is stored on the device, so it opens without a network.
- **Faster loads**: after the first visit, the app files come from the cache instead of the server.

> A PWA does **not** make the data available offline. Prices, availability and bookings always come from the server (see [section 3](#3-how-a-page-loads)). Why we chose this is explained in [section 8](#8-why-rise-is-not-offline-first).

```mermaid
flowchart LR
    Guest([Guest]) --> Page[Blazor page]
    Page -->|app files| SW{{Service worker}}
    SW -->|in cache| Cache[(Cache on the device)]
    SW -->|not in cache| Server[Rise server]
    Page -->|/api/...| Server
```

---

## 2. The pieces in Rise

All the PWA files live in the client project, `src/Rise.Client`.

| File | What it does |
| --- | --- |
| `wwwroot/manifest.webmanifest` | Name ("Stazzu La Vigna di Maria", short name "La Vigna"), colours, start URL and icons |
| `wwwroot/icon-pwa-192.png`, `icon-pwa-512.png` | The app icons made from the logo |
| `wwwroot/icon-pwa-maskable-512.png` | Icon with a safe margin, Android can cut it into a circle or a rounded square |
| `wwwroot/index.html` | Links the manifest, sets the theme colour and the Apple meta tags, and registers the service worker |
| `wwwroot/service-worker.js` | The **development** worker: it does nothing, so a code change shows up right away |
| `wwwroot/service-worker.published.js` | The **published** worker: it caches the app and serves it offline |
| `Rise.Client.csproj` | `ServiceWorker` item: on `dotnet publish`, the published worker replaces the development one. `ServiceWorkerAssetsManifest` generates `service-worker-assets.js`, the list of every app file with its hash and a version number |
| `Common/OfflineHandler.cs` | Turns a failed API call into an "offline" result (see [section 4](#4-offline-api-calls)) |

```mermaid
flowchart TB
    subgraph Dev["dotnet run / dotnet watch"]
        D1[service-worker.js<br/>does nothing]
    end
    subgraph Pub["dotnet publish (Docker image, staging, production)"]
        P1[service-worker.published.js<br/>renamed to service-worker.js]
        P2[service-worker-assets.js<br/>file list + hashes + version]
        P1 --> P2
    end
    Csproj[Rise.Client.csproj<br/>ServiceWorker item] --> Dev
    Csproj --> Pub
```

> In development, the site **is not** available offline. This is on purpose: otherwise you would see the old version of your code after every change. Use the local Docker deployment to test the PWA (see [section 6](#6-test-it)).

---

## 3. How a page loads

The service worker looks at every request the page makes and decides who answers it.

```mermaid
flowchart TD
    R[Request from the page] --> Q1{GET, same site,<br/>not /api/ or /swagger?}
    Q1 -- no --> Net[Always the network]
    Q1 -- yes --> Q2{Navigation to a page,<br/>eg /rooms or /booking/details/...?}
    Q2 -- yes --> Index[index.html from the cache]
    Q2 -- no --> Q3{File in the cache?}
    Q3 -- yes --> Cached[Answer from the cache]
    Q3 -- no --> Net2[Network]
```

| Request | Answered by | Why |
| --- | --- | --- |
| A page, eg `/rooms` | `index.html` from the cache | Blazor is a single page app, the client router then shows the right page |
| App files: `.dll`, `.wasm`, `.js`, `.css`, images, translations | The cache | They only change with a new version |
| `/api/...` | **Always the network** | Prices, availability and bookings change all the time, a cached answer could show a room as free when it is not |
| `/swagger`, `POST`, `PUT`, `DELETE`, other sites (eg Stripe) | **Always the network** | They are never cached |

So offline, the guest sees the layout, the menu and the static texts, but any page that loads data shows its error message.

---

## 4. Offline API calls

Without a network, the browser's `fetch` fails and `HttpClient` throws an `HttpRequestException`. Before the PWA nobody opened the site without a network, so the services did not catch it. Now the app *does* open offline, so every page that calls the API would crash.

`OfflineHandler` is a `DelegatingHandler` added to **every** `HttpClient` of the client (`ConfigureHttpClientDefaults` in `Program.cs`). When the network fails, it answers with a **503** whose body is a normal `Result` with the status `Unavailable` and the message *"You seem to be offline. Please check your connection and try again."*

```mermaid
sequenceDiagram
    participant Page as Blazor page
    participant Service as Client service
    participant Handler as OfflineHandler
    participant Net as Network / server

    Page->>Service: GetIndexAsync(...)
    Service->>Handler: GET /api/bookings
    Handler->>Net: send
    Net--xHandler: HttpRequestException (no network)
    Handler-->>Service: 503 + Result Unavailable
    Service-->>Page: Result.Unavailable("You seem to be offline...")
    Page->>Page: shows its error message, no crash
```

A cancelled request (eg the guest leaves the page) stays cancelled: only a real network failure becomes the offline answer.

### The client service must read the 503 as a Result

The handler only helps if the service **reads** the body. `GetFromJsonAsync` calls `EnsureSuccessStatusCode()` first, so it throws again on the 503 and the page still crashes.

| ❌ Throws offline | ✅ Gives a Result |
| --- | --- |
| `await httpClient.GetFromJsonAsync<Result<T>>(url)` | `var response = await httpClient.GetAsync(url);`<br/>`return await ResultReader.ReadAsync<T>(response);` |

`ResultReader` (`Common/ResultReader.cs`) reads the `Result` from the body and checks that it matches the HTTP status. If the body is not a `Result` (eg a 401 or an empty 500), it returns an error result instead of something that looks like a success.

---

## 5. Updates

Each `dotnet publish` gives the app a new version in `service-worker-assets.js`. The browser compares the worker with the server on every visit (`updateViaCache: 'none'` in `index.html`).

```mermaid
sequenceDiagram
    participant B as Browser
    participant S as Server
    participant Old as Worker v1 (active)
    participant New as Worker v2

    B->>S: visit, is service-worker.js still the same?
    S-->>B: no, new version
    B->>New: install: download and cache all files of v2
    Note over Old,New: v2 waits, the open tabs keep using v1
    B->>B: guest closes every tab / window of the app
    B->>New: activate: delete the v1 cache
    Note over New: next visit runs v2
```

What this means:

- A new version shows up **after the guest closes every tab of the app** and opens it again, not on a simple reload.
- An old and a new version are never mixed: each version has its own cache (`offline-cache-<version>`), and the old cache is deleted when the new worker takes over.
- The files are downloaded with their hash (`integrity`), so a corrupt or half-updated file is rejected.

---

## 6. Test it

The PWA only works on a published build, so use the local test deployment (see [DEPLOYMENT.md, Part A](DEPLOYMENT.md#part-a-local-test-deployment)).

```bash
docker compose -f docker-compose.local.yml up -d --build
```

Then open http://localhost:8080 in Chrome or Edge.

| Check | How |
| --- | --- |
| The manifest is valid | DevTools → **Application** → **Manifest**: name, icons and no errors |
| The worker runs | DevTools → **Application** → **Service workers**: `service-worker.js` is *activated and running* |
| The cache is filled | DevTools → **Application** → **Cache storage** → `offline-cache-...` lists the DLLs, CSS and images |
| Install | The install icon in the address bar (or menu → *Install La Vigna*). On a phone: *Add to Home screen* |
| Offline start | DevTools → **Network** → **Offline**, or stop the Docker app, then reload: the site still opens |
| Offline pages | While offline, open a page that loads data (eg the rooms or, as admin, the bookings): it shows the offline message and does not crash |
| A new version | Change something, rebuild the image, close **all** tabs of the app and open it again |

> To start from scratch: DevTools → **Application** → **Storage** → *Clear site data*.

---

## 7. Rules for developers

- **Never use `GetFromJsonAsync` in a client service.** Use `GetAsync` + `ResultReader.ReadAsync`, so the page gets a `Result` offline and on every server error.
- **Pages must handle a failed `Result`.** Show `result.Errors` or a friendly message, never assume `IsSuccess`.
- **Never cache API data in the service worker.** `/api/` is excluded on purpose (see [section 3](#3-how-a-page-loads)).
- **A new kind of static file** (eg `.svg`, `.webp`) must be added to `offlineAssetsInclude` in `service-worker.published.js`, otherwise it is not available offline.
- **Changing the worker**: edit `service-worker.published.js` and test it with the Docker deployment, the development worker does nothing.

### Known limitation

When the app is reloaded offline, `CookieAuthenticationStateProvider` cannot reach `/api/identity/accounts/info`, so the user is shown as logged out until the network is back. The admin pages are therefore only reachable offline if the admin was already logged in before the connection dropped.

---

## 8. Why Rise is not offline first

### The offline first principle

An **offline first** app treats the network as optional. It keeps its own copy of the data on the device and works with that copy first:

1. **Local cache**: the data the user needs (eg rooms, prices, own bookings) is stored on the device, in IndexedDB or the Cache Storage.
2. **Read locally**: a page shows the local copy right away, and refreshes it in the background when the network is there.
3. **Write locally**: changes (eg a new booking) are saved on the device first and put in a queue.
4. **Sync**: when the connection comes back, the queue is sent to the server (eg with Background Sync) and conflicts are resolved.

```mermaid
flowchart LR
    Page[Page] -->|read / write| Local[(Local data<br/>on the device)]
    Local -->|sync when online| Server[Server]
    Server -->|updates| Local
```

This fits apps where the user works with their **own** data and conflicts are rare, eg notes, to-do lists or a field service app.

### Why we left it out

Rise only uses the PWA for the **look and feel**: installable, own window, own icon and colours, and the app shell (layout, menu, styles) opens without a network. The **offline functionality for data** was left out on purpose:

| Reason | Explanation |
| --- | --- |
| **Not required** | The customer did not ask for offline use. The requirements only ask for a responsive, mobile first site that can be installed as an app |
| **Data must be live** | Availability and prices change all the time and are shared by every guest. A cached answer could show a room as free that was just booked by someone else |
| **Bookings need the server** | A booking must be checked against the other bookings and paid with Stripe. A booking queued offline could fail later, after the guest already thinks the room is theirs |
| **Little benefit** | A guest books a stay a few times a year and is online while doing it. There is no work that has to go on without a network |
| **Cost and risk** | Local storage, a sync queue, conflict handling and cache invalidation are a lot of extra code to build and test, and personal data on the device is an extra GDPR concern |

So offline, the guest sees the site's layout and a clear "you seem to be offline" message (see [section 4](#4-offline-api-calls)), instead of old or wrong data.

> If offline use is ever needed, a safe first step would be read only: cache public, rarely changing data (eg room descriptions and photos) with a *stale while revalidate* strategy, and keep availability, prices and bookings online only.

---

## Further reading

- [Blazor PWA, Microsoft docs](https://learn.microsoft.com/aspnet/core/blazor/progressive-web-app)
- [Offline caveats for Blazor](https://aka.ms/blazor-offline-considerations)
- [Web app manifest, MDN](https://developer.mozilla.org/docs/Web/Manifest)
- [Service Worker API, MDN](https://developer.mozilla.org/docs/Web/API/Service_Worker_API)
