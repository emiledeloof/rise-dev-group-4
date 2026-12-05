# Kubernetes configuration

This directory holds everything that runs the Rise application in the Kubernetes cluster:
the application manifests (Kustomize), the Argo CD definitions that deploy them, and the
self-hosted GitHub Actions runners (ARC) that build them.

The cluster itself is set up and documented in the ops repository
([`HOGENT-RISE/devops-ops-2627-group-12`](https://github.com/HOGENT-RISE/devops-ops-2627-group-12),
directory `kubernetes/`). That repository also manages the database server the pods connect to.

## Contents

```
.config/
├── README.md                  ← this file: overview, flows, operations
├── base/                      ← manifests shared by every environment       → base/README.md
│   ├── kustomization.yaml
│   ├── deployment.yaml        ← rise-server: 3 replicas, probes, limits, per-pod log volume
│   ├── service.yaml           ← ClusterIP rise-server-service, port 80 → 8080, sticky sessions
│   ├── pdb.yaml               ← PodDisruptionBudget, max. 1 pod down during maintenance
│   ├── ingress.yaml           ← Traefik ingress, host filled in per environment
│   ├── migrate-job.yaml       ← rise-migrate: database migrations before every sync
│   ├── smoke-test-job.yaml    ← rise-smoke-test: checks the app after every sync
│   ├── networkpolicy.yaml     ← default deny, then only the traffic Rise needs
│   └── maintenance/           ← maintenance page shown when rise-server is down → base/maintenance/README.md
├── overlays/                  ← per-environment changes                     → overlays/README.md
│   ├── staging/               ← namespace staging, pinned emiledeloofhg/devops:src-<hash>
│   └── production/            ← namespace production, pinned emiledeloofhg/devops:<version>
└── arc/                       ← Actions Runner Controller (CI runners in the cluster) → arc/README.md
    ├── applications.yaml
    ├── values-rise-build.yaml
    └── runner/Dockerfile
```

## The big picture

```
                 GitHub (emiledeloof/rise-dev-group-4)
   push main ─────────────┐                     ┌──────────── tag vX.Y.Z
                          ▼                     ▼
             staging.yaml (Actions)        uat.yaml (Actions)
             build on ARC runner           ARC runner, no build: retag the
             push emiledeloofhg/devops     tested src-<hash> as X.Y.Z,
                  :src-<hash>              backup DB, commit newTag to `release`
             commit newTag to `main`
                          │                     │
                          ▼                     ▼
   ┌──────────────────── k3s cluster ──────────────────────────────────┐
   │  argocd namespace: Argo CD watches git                            │
   │    rise-staging     ← main    : .config/overlays/staging          │
   │    rise-production  ← release : .config/overlays/production       │
   │    arc-controller   ← OCI Helm chart                              │
   │    arc-rise-build   ← OCI Helm chart + main:.config/arc/values…   │
   │                                                                   │
   │  staging ns:    rise-server (3 pods) ─┐                           │
   │  production ns: rise-server (3 pods) ─┤  Traefik ingress          │
   │  arc-systems:   ARC controller + listener                         │
   │  arc-runners:   ephemeral runner pods (one per CI job)            │
   └───────────────────────────────────────┼───────────────────────────┘
                                           │ PostgreSQL 5432
                                           ▼
                            DB server 10.11.2.113 (managed by Ansible)
                            databases: devops (production), devops-test (staging)
```

Key points:

- **GitOps.** The cluster state for the app comes from git. Argo CD compares the manifests in
  this directory with what runs in the cluster and fixes any difference (`selfHeal: true`).
  Resources removed from git are deleted from the cluster (`prune: true`).
- **One base, two overlays.** Staging and production run the same manifests. The overlays
  only change the namespace, the image and the ingress host.
- **The database is outside the cluster.** Both environments use the PostgreSQL server
  managed by Ansible in the ops repo. Pods reach it from their node's IP, which is why the
  nodes are listed in that repo's Ansible inventory (group `k3s_cluster`), from which the DB server's
  `pg_hba.conf` and firewall rules are generated.
- **Secrets are not in git.** Ansible in the ops repo creates `rise-secrets`; `regcred` is
  created by hand in each namespace (see [Secrets](#secrets)).
- **Only the traffic Rise needs.** NetworkPolicies deny everything else in both namespaces
  (see `base/README.md`).
- **TLS ends outside the cluster.** The external reverse proxy terminates HTTPS and forwards
  plain HTTP to Traefik on port 80 (see the ops repo's `kubernetes/README.md`).

## Environments

| | Staging | Production |
| --- | --- | --- |
| Namespace | `staging` | `production` |
| Argo CD Application | `rise-staging` | `rise-production` |
| Git branch Argo CD follows | `main` | `release` |
| Overlay | `overlays/staging` | `overlays/production` |
| Image | `emiledeloofhg/devops:src-<hash>`, pinned in git | `emiledeloofhg/devops:<version>`, the same image retagged, pinned in git |
| Deployed by | `staging.yaml` on every push to `main` | `uat.yaml` on every tag `vX.Y.Z` |
| How a new version reaches the pods | the pipeline commits the new `newTag` to `main`, Argo CD rolls it out | the pipeline commits the new `newTag` to `release`, Argo CD rolls it out |
| Rollback | `git revert` the `ci: deploy src-<hash> to staging` commit | `git revert` the `ci: deploy X.Y.Z to production` commit |
| Host | `staging.bnb1-gent01.vichogent.be` | `bnb1-gent01.vichogent.be` |
| Database | `devops-test` | `devops` |

Production runs only in the cluster; the old Docker deployment on the prod VM is gone, and
that VM (`web`) is now a cluster node.

## Argo CD Applications

Argo CD runs in the `argocd` namespace. The Rise Applications are configured in two places:

| Name | Kind | Defined in | Source | Destination namespace |
| --- | --- | --- | --- | --- |
| `rise-staging` | Application, generated by ApplicationSet `rise` | ops repo `kubernetes/rise-applications.yaml` | git `main`, path `.config/overlays/staging` | `staging` |
| `rise-production` | Application, generated by ApplicationSet `rise` | ops repo `kubernetes/rise-applications.yaml` | git `release`, path `.config/overlays/production` | `production` |
| `arc-controller` | Application | `arc/applications.yaml` | Helm chart `gha-runner-scale-set-controller` 0.15.1 (OCI) | `arc-systems` |
| `arc-rise-build` | Application (2 sources) | `arc/applications.yaml` | Helm chart `gha-runner-scale-set` 0.15.1 + values from git `main` | `arc-runners` |
| `arc-helm-charts` | Secret (repository) | `arc/applications.yaml` | registers `ghcr.io/actions/actions-runner-controller-charts` as OCI Helm repo | `argocd` |

All Applications use `syncPolicy.automated` with `prune` and `selfHeal`, and
`CreateNamespace=true`, so nothing needs to be created by hand except the secrets.

### `rise-staging` and `rise-production` come from the ops repo

Both Applications are generated by the ApplicationSet `rise` in the ops repository
(`kubernetes/rise-applications.yaml`, documented in that repo's `kubernetes/README.md`). Its
Ansible play applies it on every push to the ops repo's `main`, which also covers a cluster rebuild.

Don't edit these Applications in the UI or with `kubectl`: the ApplicationSet undoes it. The one
exception is `selfHeal`, which the emergency maintenance procedure
([base/maintenance/README.md](base/maintenance/README.md)) turns off and on again.

### Repository access

| Repository | Type | Credentials in Argo CD |
| --- | --- | --- |
| `git@github.com:emiledeloof/rise-dev-group-4.git` | git (SSH) | repository secret `repo-1608328438` (SSH key) |
| `ghcr.io/actions/actions-runner-controller-charts` | Helm (OCI, public) | repository secret `arc-helm-charts`, no credentials |

List them with:

```bash
kubectl -n argocd get secret -l argocd.argoproj.io/secret-type=repository
```

## Secrets

None of these are in git. Each namespace that runs the app needs two secrets, and the ARC
runners two more:

| Secret | Type | Namespace(s) | Used by | Contents |
| --- | --- | --- | --- | --- |
| `rise-secrets` | Opaque | `staging`, `production` | `envFrom` in `deployment.yaml` | every environment variable the app needs (see below) |
| `regcred` | `kubernetes.io/dockerconfigjson` | `staging`, `production` | `imagePullSecrets` in `deployment.yaml` | Docker Hub login for the private images |
| `arc-github-app` | Opaque | `arc-runners` | ARC scale set | GitHub App ID, installation ID, private key |
| `ghcr-pull` | `kubernetes.io/dockerconfigjson` | `arc-runners` | runner pods | classic PAT with `read:packages` for `ghcr.io/emiledeloof/rise-runner` |

The ARC secrets are explained in [arc/README.md](arc/README.md).

### `rise-secrets`

Ansible in the ops repo manages it (roles `app` and `k8s_secret`, host `k3s-control`). It
writes the values from its vault to env files on the control plane:

- `/opt/rise/.env`: production values (database `devops`, production Stripe URLs)
- `/opt/rise/.env-test`: staging values (database `devops-test`, staging Stripe URLs)

and turns them into `rise-secrets` in `production` and `staging` on every playbook run. When the
secret changes it also restarts `rise-server`, because pods only read it at startup. To change a
value, edit it in the ops repo (`ansible/group_vars/all/app.yaml` or the vault) and let the ops
pipeline run.

| Key | Example / note |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production`, `Staging` for staging (also the `env` label of the logs in Loki) |
| `ConnectionStrings__DatabaseConnection` | `Host=10.11.2.113;Port=5432;Database=devops;Username=devops;Password=…` |
| `Database__MigrateOnStartup` | `true`; overridden to `false` in the Deployment (migrations run in the `rise-migrate` Job) |
| `Database__Seed` | `false` |
| `Database__Admin__Email`, `Database__Admin__Password` | only needed when `Database__Seed` is `true`: login of the seeded admin |
| `Stripe__SecretKey` | Stripe secret key |
| `Stripe__WebhookSecret` | Stripe webhook signing secret |
| `Stripe__SuccessUrl` | `https://<host>/booking/confirmation?session_id={CHECKOUT_SESSION_ID}` |
| `Stripe__CancelUrl` | `https://<host>/payment/cancel` |
| `Loki__Url` | `http://loki.monitoring.svc.cluster.local:3100`; empty turns the Loki sink off |
| `DataProtection__Certificate`, `DataProtection__CertificatePassword` | base64 `.pfx` that encrypts the auth cookie keys stored in the database, and its password; empty = keys unencrypted. How to make and renew it: `docs/AUTHENTICATION.md` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | `http://alloy.monitoring:4318`: Grafana Alloy, traces and metrics over OTLP/HTTP; empty turns OpenTelemetry off (see `docs/OBSERVABILITY.md`) |
| `OTEL_EXPORTER_OTLP_PROTOCOL` | optional, `http/protobuf` by default (`appsettings.json`); `grpc` uses port 4317 (both are open in `networkpolicy.yaml`) |

By hand, on `k3s-control` (the same command the role runs):

```bash
kubectl create secret generic rise-secrets -n production --from-env-file=/opt/rise/.env --dry-run=client -o yaml | kubectl apply -f -
kubectl rollout restart deployment/rise-server -n production
```

The next playbook run overwrites manual changes with the values from Ansible.

### `regcred`

```bash
kubectl create secret docker-registry regcred -n production --docker-server=https://index.docker.io/v1/ --docker-username=<docker hub user> --docker-password=<access token>
```

Use a Docker Hub **access token** with read-only scope, not a password. Create the same secret
in `staging`: both environments pull from `emiledeloofhg/devops`.

## How a change reaches the cluster

### Application code (staging)

1. A PR is merged into `main`.
2. `staging.yaml`, job `build-test-env` (ARC runner `rise-build`), computes the **source tag**
   `src-<hash>`: a hash of `src/`, `Dockerfile` and `.dockerignore`. If
   `emiledeloofhg/devops:src-<hash>` already exists (e.g. a merge that only changed docs or
   tests), it skips the build; otherwise it builds the `Dockerfile` and pushes that tag.
3. Job `update-manifest` (also on `rise-build`) sets `newTag: "src-<hash>"` in
   `overlays/staging/kustomization.yaml` and pushes the commit
   `ci: deploy src-<hash> to staging [skip ci]` to `main` with the SSH deploy key in secret
   `STAGING_DEPLOY` (environment `staging`). If `main` moved in the meantime, it rebases and
   retries (3 attempts). If staging already runs that tag, there's nothing to commit.
4. Argo CD notices the new commit on `main` and starts a rolling update: one new pod at a time
   (`maxSurge: 1`), and every new pod has to pass its readiness probe before an old pod is
   stopped (`maxUnavailable: 0`).
5. When every pod is healthy, the PostSync Job `rise-smoke-test` checks `/` and
   `/api/rooms?take=0`. Only then does the sync succeed and Argo CD posts
   "✅ rise-staging deployed" with the image tag to Discord; a failing check posts
   "❌ rise-staging sync failed" instead (`base/README.md`, `smoke-test-job.yaml`).

Runs are serialized (`concurrency: deploy-staging`), so two quick merges deploy in order
instead of racing. Pushes with a deploy key trigger workflows (unlike `GITHUB_TOKEN`), so the
bot commit carries `[skip ci]` and the trigger ignores `.config/overlays/staging/**`; without
that the pipeline would loop.

The ruleset on `main` requires a PR and the `ci` check, and only lets **deploy keys** bypass
that. `GITHUB_TOKEN` can't push there. If `STAGING_DEPLOY` is missing, `actions/checkout`
falls back to `GITHUB_TOKEN` over HTTPS and the push fails with `GH013: Repository rule
violations`, so the job checks the secret first. To set it up:

```bash
ssh-keygen -t ed25519 -N '' -C staging-deploy -f staging_deploy
```

Add `staging_deploy.pub` under **Settings → Deploy keys** with **Allow write access**, and
`staging_deploy` (the private key) as secret `STAGING_DEPLOY` under **Settings →
Environments → staging**. Then delete both files.

### Application code (production)

1. `main` is merged into `release` with a merge commit (see `docs/DEPLOYMENT.md`).
2. A tag `vX.Y.Z` is pushed on `release`.
3. `uat.yaml`, every job on the ARC runner `rise-build`:
   1. `promote`: checks that the tag is on `release`, computes the same `src-<hash>` as
      staging and copies `emiledeloofhg/devops:src-<hash>` to `:X.Y.Z` in the registry. There
      is no build: production runs the exact image staging tested. If that source was never
      built by staging, the job fails; merge it through `main` first.
   2. `backup`: SSHs to the DB server and makes a labelled backup `pre-deploy-X.Y.Z`.
   3. `update-manifest`: checks out `release`, sets `newTag: "X.Y.Z"` in
      `overlays/production/kustomization.yaml` and pushes the commit
      `ci: deploy X.Y.Z to production` with the `RELEASE_DEPLOY` SSH key. No workflow
      triggers on pushes to `release`, so this doesn't start another run.
   4. `notify`: posts the result of all jobs to Discord.
4. Argo CD notices the new commit on `release` (it polls git every few minutes, or click
   **Refresh**) and rolls out the new image with the same rolling update as staging, followed by
   the same `rise-smoke-test` and Discord message.

A green `update-manifest` job means the version is committed, not that the pods run it yet.
The Argo CD message "✅ rise-production deployed" in Discord means it runs and passed the smoke
test. Or check Argo CD or `kubectl rollout status deployment/rise-server -n production`.

### Manifest changes

Changes under `.config/base` or `.config/overlays` reach staging when they are merged into
`main` and production when `main` is merged into `release`. No pipeline is involved: Argo CD
picks them up itself. Changes to `.config/base` therefore always reach **both** environments.

### Runner changes

Changes to `.config/arc/values-rise-build.yaml` are applied by Argo CD from `main`. Changes to
`.config/arc/applications.yaml` are **not** picked up automatically: that file is applied by
hand with `kubectl apply` (it defines the Applications themselves).

## Working with the manifests

Render what Argo CD will apply, without touching the cluster:

```bash
kubectl kustomize .config/overlays/staging
kubectl kustomize .config/overlays/production
```

Compare with the live cluster before merging:

```bash
kubectl diff -k .config/overlays/production
```

Validate against the cluster's API without changing anything:

```bash
kubectl apply -k .config/overlays/staging --dry-run=server
```

Don't `kubectl apply -k` for real: Argo CD owns these resources. Commit the change instead,
or Argo CD's self-heal will revert manual changes within a few minutes.

## Common operations

| Task | Command |
| --- | --- |
| Status of everything | `kubectl get deploy,rs,pods,svc,ingress,pdb -n production` |
| Which image runs | `kubectl get deploy rise-server -n production -o jsonpath='{.spec.template.spec.containers[0].image}'` |
| Rollout progress | `kubectl rollout status deployment/rise-server -n production` |
| App logs (all pods) | `kubectl logs -n production -l app=rise --tail=100 -f` |
| Logs of a crashed container | `kubectl logs -n production <pod> --previous` |
| Why a pod doesn't start | `kubectl describe pod -n production <pod>` (see **Events** at the bottom) |
| Recent events | `kubectl get events -n production --sort-by=.lastTimestamp` |
| Restart all pods | `kubectl rollout restart deployment/rise-server -n production` |
| Shell in a pod | `kubectl exec -it -n production <pod> -- /bin/bash` |
| File logs of a pod | `kubectl exec -n production <pod> -- ls -l /app/Logs` |
| Argo CD sync state | `kubectl get applications -n argocd` |
| Force Argo CD to re-read git | `kubectl -n argocd annotate application rise-production argocd.argoproj.io/refresh=hard --overwrite` |
| Resource usage | `kubectl top pods -n production` (needs metrics-server, included in k3s) |

Scaling: `replicas: 3` is in `base/deployment.yaml`. Changing it with `kubectl scale` is
undone by Argo CD; change the file instead (or add a `replicas` patch in an overlay).

## Troubleshooting

| Symptom | Likely cause | What to check |
| --- | --- | --- |
| Pods `ImagePullBackOff` | `regcred` missing or wrong, or the tag doesn't exist | `kubectl describe pod`, `kubectl get secret regcred -n <ns>` |
| Pods `CreateContainerConfigError` | `rise-secrets` missing | `kubectl get secret rise-secrets -n <ns>` |
| Pods restart, `Startup probe failed` | app needs more than 60 s to start, or crashes at startup | `kubectl logs --previous`; raise `failureThreshold` of the startup probe |
| Argo CD sync stuck or failed at `PreSync` | `rise-migrate` Job failed (migration error, DB unreachable) or ran over 10 min | `kubectl logs job/rise-migrate -n <ns>`; fix and sync again, the old pods keep running |
| Sync failed at `PostSync`, Discord "sync failed" naming `rise-smoke-test` | the new version is rolled out but `/` or `/api/rooms` fails (often the database) | `kubectl logs job/rise-smoke-test -n <ns>`, then the app logs; revert the deploy commit if needed |
| Pods `Running` but `0/1` ready | app answers `/` with an error | `kubectl logs`, `kubectl describe pod` (readiness probe events) |
| App logs `no pg_hba.conf entry for host "10.11.x.x"` | the node's IP isn't allowed on the DB server | add the node to the `k3s_cluster` group in the ops repo's `ansible/inventory.yaml` and run Ansible |
| App logs connection timeouts to `10.11.2.113`, Loki, Alloy or Stripe | a NetworkPolicy blocks it, or the DB server firewall | `kubectl get networkpolicy -n <ns>`; `nc -zv 10.11.2.113 5432` from the node; see `base/README.md` |
| Pod `OOMKilled` | uses more than 1 Gi | `kubectl describe pod` (Last State), raise `limits.memory` |
| Pod `Evicted` (ephemeral storage) | logs or temp files over 1 Gi | `kubectl describe pod`, check `/app/Logs` |
| Rollout stuck, old pods keep running | new pods never become ready; by design nothing is lost | `kubectl rollout status`, fix the cause, or revert the change |
| Argo CD `OutOfSync` that doesn't go away | something changes a field that's also in git | Argo CD UI → **Diff** |
| Argo CD `Unknown` / "Failed to load target state" | repository credentials or rendering error | `kubectl -n argocd logs deploy/argocd-repo-server --since=15m` |
| 404 from Traefik | ingress host doesn't match the URL used | `kubectl get ingress -n <ns>` |

## Known limitations

- The app has no health endpoint. The probes request `/`, which proves the server is up but not
  that the database is reachable.
- Migrations run in the `rise-migrate` PreSync Job before each rollout and must stay
  backward-compatible with the previous version (see `base/README.md`, `migrate-job.yaml`).
- File logs live in a per-pod `emptyDir` and disappear with the pod. Logs that must be kept
  go to Loki in the cluster (`Loki__Url`, see the ops repo's `kubernetes/README.md`).
- The ingress uses both `ingressClassName: traefik` and the deprecated
  `kubernetes.io/ingress.class` annotation. The annotation can be removed.
