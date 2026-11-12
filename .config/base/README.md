# Base manifests

The Kubernetes resources every environment shares. The overlays in `../overlays/` add a
namespace, an image and an ingress host on top. Nothing here is deployed on its own:
Argo CD always renders an overlay.

```bash
kubectl kustomize .config/overlays/staging   # base + staging changes
```

| File | Resource | Name |
| --- | --- | --- |
| `kustomization.yaml` | Kustomize entry point | lists the four files below |
| `deployment.yaml` | Deployment | `rise-server` |
| `service.yaml` | Service (ClusterIP) | `rise-server-service` |
| `pdb.yaml` | PodDisruptionBudget | `rise-server` |
| `ingress.yaml` | Ingress (Traefik) | `rise-server-ingress` |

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

- staging: Kustomize's `images:` sets `gussderuss/rise-staging:<short sha>` (`newName` + `newTag`);
- production: Kustomize's `images:` sets the tag to the released version.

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

Two variables are set directly in the manifest because they are the same everywhere:

| Variable | Value | Why |
| --- | --- | --- |
| `Serilog__WriteTo__1__Args__fileSizeLimitBytes` | `20971520` (20 MB) | `appsettings.json` allows 100 MB per log file |
| `Serilog__WriteTo__1__Args__retainedFileCountLimit` | `10` | `appsettings.json` keeps 14 files |

Together that is at most 200 MB of file logs per pod, well under the 512 Mi volume.
`WriteTo__1` is the **second** sink in `appsettings.json` (index 0 is the console). If the
developers reorder the sinks, these variables silently apply to the wrong sink.

### Probes

The app has no dedicated health endpoint, so all three probes request `/`. That's the Blazor
`index.html`, served by the ASP.NET Core app itself: a `200` means Kestrel runs and handles
requests. It does **not** check the database.

| Probe | Settings | Effect |
| --- | --- | --- |
| startup | every 5 s, 30 failures allowed | the app gets up to 150 s to start (migrations run at startup); liveness and readiness only begin after it succeeds |
| readiness | every 10 s, 3 failures | a pod that fails 3 times in a row is taken out of the Service (no traffic) but not restarted |
| liveness | every 20 s, 5 s timeout, 3 failures | a pod that hangs for about a minute is restarted |

If startup takes longer (large migration), raise the startup probe's `failureThreshold`
rather than the liveness settings.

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

Test it from inside the cluster:

```bash
kubectl run -it --rm curl -n staging --image=curlimages/curl --restart=Never -- curl -sI http://rise-server-service
```

## `pdb.yaml`

```yaml
maxUnavailable: 1
selector:
  matchLabels:
    app: rise
```

Voluntary disruptions (`kubectl drain`, k3s upgrades, node maintenance) may evict at most one
Rise pod at a time per namespace. A drain waits until the evicted pod's replacement is ready
before evicting the next one. Crashes and node failures aren't voluntary and aren't limited.

With `maxUnavailable: 1` a drain never blocks forever, even if the deployment is scaled down
to 1 replica.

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
- There is no `tls:` section, so HTTPS isn't configured for the app yet.
- The `kubernetes.io/ingress.class: "traefik"` annotation is the deprecated way of choosing the
  ingress controller and is redundant with `ingressClassName`. It can be removed.

The app runs with `UseHttpsRedirection=false` (set in the `Dockerfile`), because TLS is meant
to end at the ingress, not in the pod.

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
