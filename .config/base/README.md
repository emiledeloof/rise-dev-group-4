# Base manifests

The Kubernetes resources every environment shares. The overlays in `../overlays/` add a
namespace, an image and an ingress host on top. Nothing here is deployed on its own:
Argo CD always renders an overlay.

```bash
kubectl kustomize .config/overlays/staging   # base + staging changes
```

| File | Resource | Name |
| --- | --- | --- |
| `kustomization.yaml` | Kustomize entry point | lists the files below |
| `deployment.yaml` | Deployment | `rise-server` |
| `service.yaml` | Service (ClusterIP) | `rise-server-service` |
| `pdb.yaml` | PodDisruptionBudget | `rise-server` |
| `ingress.yaml` | Ingress (Traefik) | `rise-server-ingress` |
| `migrate-job.yaml` | Job (Argo CD PreSync hook) | `rise-migrate` |
| `smoke-test-job.yaml` | Job (Argo CD PostSync hook) | `rise-smoke-test` |
| `networkpolicy.yaml` | NetworkPolicies | `default-deny`, `allow-dns`, `allow-from-traefik`, `rise-egress`, `allow-from-smoke-test`, `smoke-test-egress` |
| `maintenance/` | Deployment, Service, Middleware | `rise-maintenance` (see `maintenance/README.md`) |

Every resource is selected by the label `app: rise`. Keep that label consistent: the Service,
the PDB and the topology spread constraint all find the pods through it.

```
Traefik ──▶ Ingress rise-server-ingress (host per overlay, path /)
              └─▶ Service rise-server-service :80
                    └─▶ pods app=rise :8080 (3 replicas, Deployment rise-server)
                          ├─ env from Secret rise-secrets
                          ├─ image pulled with Secret regcred
                          └─ /app/Logs on a per-pod emptyDir (512 Mi)
```

## `deployment.yaml`

### Replicas and rolling updates

```yaml
replicas: 3
strategy:
  type: RollingUpdate
  rollingUpdate:
    maxSurge: 1
    maxUnavailable: 0
```

- **3 replicas** so one pod (or one node) can fail without downtime.
- **`maxUnavailable: 0`, `maxSurge: 1`**: during a rollout Kubernetes first starts one extra
  pod (4 in total), waits until it is **ready**, then stops one old pod, and repeats. Capacity
  never drops below 3. If the new version never becomes ready, the rollout stops and the old
  pods keep serving: a broken release can't take the site down, it just doesn't roll out.
- A rollout needs room for one extra pod: 100m CPU and 256 Mi memory (the requests below).

### Spreading over nodes

```yaml
topologySpreadConstraints:
- maxSkew: 1
  topologyKey: kubernetes.io/hostname
  whenUnsatisfiable: ScheduleAnyway
```

The scheduler puts the replicas on different nodes where possible (at most 1 more pod on one
node than on another). `ScheduleAnyway` makes it a preference: when a node is full or down, the
pods still start on the remaining nodes instead of staying `Pending`.

### Image

`emiledeloofhg/devops:placeholder` is never deployed as such. The overlays replace it:

- staging: Kustomize's `images:` sets the tag to the source tag `src-<hash>` of the last build of `main`;
- production: Kustomize's `images:` sets the tag to the released version (the same image, retagged).

`imagePullPolicy: IfNotPresent` is the default here because both environments use unique
tags: a node that already has `1.2.0` never needs to download it again.

`imagePullSecrets: regcred` is needed because the images on Docker Hub are private. The secret
must exist in the namespace (see `../README.md`, Secrets).

### Configuration and secrets

```yaml
envFrom:
- secretRef:
    name: rise-secrets
```

Every key of the `rise-secrets` Secret becomes an environment variable. ASP.NET Core maps
`__` to `:`, so `ConnectionStrings__DatabaseConnection` overrides
`ConnectionStrings:DatabaseConnection` from `appsettings.json`. The list of keys is in
`../README.md`.

These variables are set directly in the manifest because they are the same everywhere:

| Variable | Value | Why |
| --- | --- | --- |
| `Database__MigrateOnStartup` | `false` | overrides the secret: migrations run in the `rise-migrate` Job, not in the pods |
| `Serilog__WriteTo__1__Args__fileSizeLimitBytes` | `20971520` (20 MB) | `appsettings.json` allows 100 MB per log file |
| `Serilog__WriteTo__1__Args__retainedFileCountLimit` | `10` | `appsettings.json` keeps 14 files |

Together that is at most 200 MB of file logs per pod, well under the 512 Mi volume.
`WriteTo__1` is the **second** sink in `appsettings.json` (index 0 is the console). If the
developers reorder the sinks, these variables silently apply to the wrong sink.

### Probes

The app has two health endpoints (code: `Rise.Server/Health/HealthEndpoints.cs`). They answer
`200 Healthy` or `503 Unhealthy`, never details, because they can also be reached through Traefik.

| Endpoint | Checks | Used by |
| --- | --- | --- |
| `/health/live` | nothing: the process answers requests | startup and liveness |
| `/health/ready` | the database can be reached (opens a connection, reads no table) | readiness |

| Probe | Settings | Effect |
| --- | --- | --- |
| startup | `/health/live`, every 5 s, 12 failures allowed | the app gets up to 60 s to start; liveness and readiness only begin after it succeeds |
| readiness | `/health/ready`, every 10 s, 3 s timeout, 3 failures | a pod that fails 3 times in a row is taken out of the Service (no traffic) but not restarted |
| liveness | `/health/live`, every 20 s, 5 s timeout, 3 failures | a pod that hangs for about a minute is restarted |

Liveness never checks the database on purpose: when PostgreSQL is down, restarting every pod
can't fix it and only adds a crash loop on top. Readiness does: when no pod can reach the
database, all pods turn unready and Traefik shows the maintenance page (`maintenance/README.md`)
instead of a site whose every API call fails. They become ready again on their own when the
database is back.
A database that hangs instead of refusing connections makes `/health/ready` wait too; the
readiness probe's 3 s `timeoutSeconds` counts that as a failure, so it ends the same way.

If startup takes longer, raise the startup probe's `failureThreshold` rather than the
liveness settings. Migrations don't count here: they run in the `rise-migrate` Job.

### Resources

```yaml
requests:
  cpu: 100m
  memory: 256Mi
  ephemeral-storage: 256Mi
limits:
  memory: 1Gi
  ephemeral-storage: 1Gi
```

- **Requests** are what the scheduler reserves on a node. 3 replicas need 300m CPU and
  768 Mi memory per environment, plus one extra pod during a rollout.
- **Memory limit 1 Gi**: above that the container is killed (`OOMKilled`) and restarted.
- **No CPU limit** on purpose: a CPU limit throttles the app even when the node has idle CPU,
  which mostly shows up as slow responses. The request still guarantees its share.
- **Ephemeral storage** covers the container's writable layer and the `emptyDir` log volume.
  Above 1 Gi the pod is evicted instead of filling the node's disk.

Check actual usage with `kubectl top pods -n <namespace>` before changing these.

### Security context

```yaml
securityContext:
  runAsNonRoot: true
  allowPrivilegeEscalation: false
  capabilities:
    drop: ["ALL"]
```

The image already runs as the non-root `$APP_UID` user (see the `Dockerfile`).
`runAsNonRoot` makes Kubernetes refuse to start it if that ever changes. The app listens on
8080, so it needs no capabilities. `readOnlyRootFilesystem` isn't set: .NET writes temporary
files and that hasn't been tested.

### Log volume

```yaml
volumes:
- name: rise-logs
  emptyDir:
    sizeLimit: 512Mi
```

Serilog writes daily log files to `/app/Logs`. Each pod has its own `emptyDir` there:

- it is created empty when the pod starts and **deleted when the pod is deleted**
  (a container restart keeps it);
- above 512 Mi the pod is evicted.

This replaced a single `ReadWriteOnce` PersistentVolumeClaim shared by all replicas. With
k3s' local-path storage that forced all 3 pods onto the node holding the volume (no spreading,
no failover) and made them write to the same files, and the 1 Gi volume was smaller than
Serilog's 1.4 GB maximum.

To read the file logs of a running pod:

```bash
kubectl exec -n production <pod> -- ls -l /app/Logs
kubectl exec -n production <pod> -- tail -n 100 /app/Logs/log_<date>.txt
```

For logs that must survive a pod, use `kubectl logs` (console sink, **Warning** and above in
production) or configure Loki.

## `migrate-job.yaml`

Database migrations run **once per sync** in a Job, not in each of the 3 pods.

```
Argo CD sync ──▶ PreSync: Job rise-migrate (new image, Database__MigrateOnly=true)
                   ├─ fails  ─▶ sync stops, the old pods keep running
                   └─ succeeds ─▶ Deployment rise-server rolls out the new image
```

- The Job uses the same image as the Deployment (the overlays' `images:` rewrites both) and
  the same `rise-secrets`. With `Database__MigrateOnly=true` the app applies the migrations,
  seeds when `Database__Seed=true`, and exits instead of serving.
- `hook-delete-policy: BeforeHookCreation`: the previous Job stays until the next sync, so its
  logs remain readable. A new Job is created on every sync (also self-heal syncs); with no
  pending migrations it does nothing.
- `backoffLimit: 1` (one retry), `activeDeadlineSeconds: 600`: a migration that takes longer
  than 10 minutes fails the sync. Raise it before deploying a known long migration.
- On failure the app exits with code 1, so the Job (and the sync) fails instead of rolling out
  a version whose schema isn't there.

**Migrations must stay backward-compatible.** The Job migrates *before* the rolling update,
so the old pods serve on the new schema until they're replaced. Add columns and tables first
and remove old ones in a later release (expand/contract). For a change that breaks the old
version, use planned maintenance (`maintenance/README.md`): scale to 0 in one commit, deploy the
new version in the next. The Job then migrates while no pods are running.

```bash
kubectl -n staging get jobs,pods -l app=rise-migrate
kubectl -n staging logs job/rise-migrate
```

## `smoke-test-job.yaml`

A quick check that the new version works, once per sync, **after** the rollout:

```
Argo CD sync ──▶ PreSync: rise-migrate ──▶ rolling update ──▶ all resources Healthy
                   ──▶ PostSync: Job rise-smoke-test (curl → rise-server-service)
                         ├─ succeeds ─▶ sync Succeeded ─▶ Discord "✅ rise-<env> deployed"
                         └─ fails    ─▶ sync Failed    ─▶ Discord "❌ rise-<env> sync failed"
```

| Check | Request | Proves |
| --- | --- | --- |
| Blazor client | `GET /` | Kestrel serves the client |
| API + database | `GET /api/rooms?take=0` | the API works and reaches PostgreSQL (anonymous endpoint, reads the rooms table) |

- Argo CD only starts PostSync hooks when every resource is Healthy, so the Discord success message
  means: migrated, rolled out **and** answering. The messages are defined in the ops repo
  (`kubernetes/argocd-notifications.yaml`).
- It calls the Service directly, not through Traefik or the public URL; the public URL is covered
  by the ops repo's blackbox probes. The NetworkPolicies `allow-from-smoke-test` and
  `smoke-test-egress` open exactly that path.
- A failure **doesn't roll back**: the new pods already serve. It marks the sync as failed so the
  team hears about it. Roll back by reverting the deploy commit (`../overlays/README.md`).
- curl retries every check 5 times (3 s apart, 10 s timeout), the Job runs once (`backoffLimit: 0`)
  and at most 2 minutes. `hook-delete-policy: BeforeHookCreation` keeps the last Job for its logs.
- Like `rise-migrate`, it runs on every sync, also self-heal syncs; the Discord messages are sent
  once per revision, so those stay quiet.

```bash
kubectl -n staging logs job/rise-smoke-test
```

## `service.yaml`

```yaml
type: ClusterIP
ports:
  - port: 80
    targetPort: 8080
```

A cluster-internal address for the pods. Port 80 on the Service forwards to 8080 in the
containers. Only pods that pass their readiness probe receive traffic. The Service isn't
reachable from outside the cluster; that's the ingress' job.

### Sticky sessions

```yaml
traefik.ingress.kubernetes.io/service.sticky.cookie: "true"
traefik.ingress.kubernetes.io/service.sticky.cookie.name: rise_affinity
```

Traefik sets a cookie `rise_affinity` on the first response and sends every later request of
that browser to the same pod (`secure`, `httponly`, `samesite: lax`). When that pod goes away,
the browser is moved to another one. The annotations are on the Service, not the Ingress,
because Traefik reads load-balancer settings from the Service.

The admin login no longer needs them: the Data Protection keys of the auth cookie are in the
database and shared by every pod (see `docs/AUTHENTICATION.md`), so a cookie made by one pod
works on the others and survives a deploy.

Test it from inside the cluster:

```bash
kubectl run -it --rm curl -n staging --image=curlimages/curl --restart=Never -- curl -sI http://rise-server-service
```

## `pdb.yaml`

```yaml
maxUnavailable: 1
unhealthyPodEvictionPolicy: AlwaysAllow
selector:
  matchLabels:
    app: rise
```

Voluntary disruptions (`kubectl drain`, k3s upgrades, node maintenance) may evict at most one
Rise pod at a time per namespace. A drain waits until the evicted pod's replacement is ready
before evicting the next one. Crashes and node failures aren't voluntary and aren't limited.

With `maxUnavailable: 1` a drain never blocks forever, even if the deployment is scaled down
to 1 replica.

`unhealthyPodEvictionPolicy: AlwaysAllow`: a pod that isn't ready can always be evicted. With
the default policy, a database outage (every pod fails `/health/ready`, see Probes) would block
every drain until the database is back, although evicting those pods takes nothing away.

## `ingress.yaml`

```yaml
ingressClassName: traefik
rules:
- host: placeholder.local
  http:
    paths:
    - path: /
      pathType: Prefix
      backend:
        service:
          name: rise-server-service
          port:
            number: 80
```

Traefik (installed by k3s) routes requests for the host to the Service. The host is a
placeholder: each overlay's `patch-ingress.yaml` sets the real one.

- `pathType: Prefix` with `/` sends every path to the app, which is what the Blazor client and
  the API need.
- There is no `tls:` section: the external reverse proxy terminates HTTPS and forwards plain
  HTTP to Traefik.
- The overlays' patches also add the annotation
  `traefik.ingress.kubernetes.io/router.middlewares: <namespace>-maintenance@kubernetescrd`, which
  turns on the maintenance page (`maintenance/README.md`).
- The `kubernetes.io/ingress.class: "traefik"` annotation is the deprecated way of choosing the
  ingress controller and is redundant with `ingressClassName`. It can be removed.

The app runs with `UseHttpsRedirection=false` (set in the `Dockerfile`), because TLS is meant
to end at the ingress, not in the pod.

## `networkpolicy.yaml`

Each namespace starts from **default deny**, in and out, and opens only what Rise needs:

| Policy | Pods | Allows |
| --- | --- | --- |
| `default-deny` | all | nothing (in and out) |
| `allow-dns` | all | out to CoreDNS in `kube-system`, port 53 UDP/TCP |
| `allow-from-traefik` | `app: rise`, `app: rise-maintenance` | in from Traefik in `kube-system`, port 8080 |
| `rise-egress` | `app: rise`, `app: rise-migrate` | out to PostgreSQL `10.11.2.113:5432`, Loki in `monitoring` port 3100, Alloy (OTLP collector) in `monitoring` ports 4317/4318, and any **public** address on 443 (Stripe) and 587/465 (SMTP) |
| `allow-from-smoke-test` | `app: rise` | in from the `rise-smoke-test` Job, port 8080 |
| `smoke-test-egress` | `app: rise-smoke-test` | out to the `app: rise` pods, port 8080 |

- The DB server is outside the cluster, so it's an `ipBlock`. If its IP changes, change it here.
- NetworkPolicies can't match hostnames, so Stripe is "any address outside the private ranges on
  443". The pods can't reach anything else on the private network.
- Nothing else can reach the pods: not other namespaces, and not the pods of the same namespace.
  `kubectl port-forward` still works, it doesn't go through the pod network.
- A new dependency (another API, a cache) needs a rule here, or the pods time out on it.

Test a connection with the same labels as the app:

```bash
kubectl -n staging run np-test --rm -it --labels app=rise-migrate --image=nicolaka/netshoot -- nc -zv -w 5 10.11.2.113 5432
```

## Changing the base

Everything here reaches **both** environments: staging when merged to `main`, production when
`main` is merged into `release`. Before merging:

```bash
kubectl kustomize .config/overlays/staging > /tmp/staging.yaml
kubectl kustomize .config/overlays/production > /tmp/production.yaml
kubectl diff -k .config/overlays/staging
```

Things that cause a rollout (new pods) when they change: anything under
`spec.template` (image, env, probes, resources, volumes, labels). Things that don't: `replicas`,
the Service, the PDB and the Ingress.

Removing a resource from `kustomization.yaml` deletes it from the cluster (Argo CD runs with
`prune: true`), including PersistentVolumeClaims and the data on them.
