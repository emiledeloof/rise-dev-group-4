# Maintenance page

When rise-server can't serve requests, visitors see a branded "We'll be back shortly" page
instead of Traefik's bare `502 Bad Gateway` / `503 Service Unavailable` / `404 page not found`.

## How it works

```
visitor ──▶ Traefik ──▶ router for rise-server-ingress
                          │  middleware <ns>-maintenance (errors)
                          ▼
                  rise-server-service ── ok ─────────────────▶ normal response
                          │
                          └─ 502 / 503 / 504, or no ready pods
                                   │
                                   ▼
                  rise-maintenance service ── GET /index.html ──▶ page, status stays 503
```

| File | What |
| --- | --- |
| `middleware.yaml` | Traefik `errors` middleware `maintenance`: swaps 502–504 responses for `/index.html` from `rise-maintenance` |
| `deployment.yaml` | 2 × `nginx-unprivileged`, spread over nodes, read-only root FS, serves the ConfigMap |
| `service.yaml` | ClusterIP `rise-maintenance`, port 80 → 8080 |
| `index.html` | the page itself, packaged by `configMapGenerator` (hash in the name, so edits roll the pods) |
| `../../overlays/*/patch-ingress.yaml` | annotation `traefik.ingress.kubernetes.io/router.middlewares: <ns>-maintenance@kubernetescrd` |

Things to know:

- **Traefik must keep routers for empty services.** Without `allowEmptyServices: true`,
  an Ingress whose Service has 0 ready pods is dropped and the visitor gets a 404 that no
  middleware sees. That's set cluster-wide in the ops repo: `kubernetes/traefik-config.yaml`.
- **Only 502–504.** Those come from Traefik when the backend is unreachable. A 500 is the app
  failing on one request; the Blazor client expects JSON from the API there, not HTML.
- **The page is self-contained.** CSS is inline and fonts fall back to Georgia/Helvetica,
  because any extra request (`/css/…`, `/images/…`) would go to the broken rise-server.
- **Status stays 503**, so search engines don't index the maintenance page as the real site.
  It reloads itself every 60 s.
- A normal rolling update never shows it (`maxUnavailable: 0`). It shows up when every pod is
  unready (crash loop, failed startup probe, all nodes with Rise pods down) or scaled to 0.

## Planned maintenance (turning it on by hand)

Scale rise-server to 0 **in git**; `kubectl scale` is undone by Argo CD's self-heal.
In the overlay's `kustomization.yaml`:

```yaml
replicas:
- name: rise-server
  count: 0
```

Commit, let Argo CD sync, and every request gets the maintenance page. Remove the block (or
revert the commit) to bring the site back. The PDB doesn't block this: it only limits
evictions, not scaling.

## Testing it

```bash
kubectl kustomize .config/overlays/staging | less            # render
kubectl -n staging scale deploy/rise-server --replicas=0     # quick test; Argo CD restores 3 within minutes
curl -i https://staging.bnb1-gent01.vichogent.be/            # expect HTTP 503 + the page
```

Edit the page and preview it locally by opening `index.html` in a browser.
