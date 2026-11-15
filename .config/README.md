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
├── argo-applications.yaml     ← Argo CD Applications for staging/production (disaster recovery copy)
├── base/                      ← manifests shared by every environment       → base/README.md
│   ├── kustomization.yaml
│   ├── deployment.yaml        ← rise-server: 3 replicas, probes, limits, per-pod log volume
│   ├── service.yaml           ← ClusterIP rise-server-service, port 80 → 8080
│   ├── pdb.yaml               ← PodDisruptionBudget, max. 1 pod down during maintenance
│   ├── ingress.yaml           ← Traefik ingress, host filled in per environment
│   └── maintenance/           ← maintenance page shown when rise-server is down → base/maintenance/README.md
├── overlays/                  ← per-environment changes                     → overlays/README.md
│   ├── staging/               ← namespace staging, pinned gussderuss/rise-staging:<short sha>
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
             build on ARC runner           build on ARC runner
             push gussderuss/rise-staging  push emiledeloofhg/devops:X.Y.Z
             commit newTag to `main`       backup DB, commit newTag to `release`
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
- **Secrets are not in git.** `rise-secrets` and `regcred` are created by hand in each namespace
  (see [Secrets](#secrets)).

## Environments

| | Staging | Production |
| --- | --- | --- |
| Namespace | `staging` | `production` |
| Argo CD Application | `rise-staging` | `rise-production` |
| Git branch Argo CD follows | `main` | `release` |
| Overlay | `overlays/staging` | `overlays/production` |
| Image | `gussderuss/rise-staging:<short sha>`, pinned in git | `emiledeloofhg/devops:<version>`, pinned in git |
| Deployed by | `staging.yaml` on every push to `main` | `uat.yaml` on every tag `vX.Y.Z` |
| How a new version reaches the pods | the pipeline commits the new `newTag` to `main`, Argo CD rolls it out | the pipeline commits the new `newTag` to `release`, Argo CD rolls it out |
| Rollback | `git revert` the `ci: deploy <sha> to staging` commit | `git revert` the `ci: deploy X.Y.Z to production` commit |
| Host | `staging.bnb1-gent01.vichogent.be` | `kubernetes.bnb1-gent01.vichogent.be` |
| Database | `devops-test` | `devops` |

Production also still runs as a Docker container on the prod VM (job `deploy` in `uat.yaml`)
until the migration to Kubernetes is finished. See [Migration status](#migration-status).

## Argo CD Applications

Argo CD runs in the `argocd` namespace. Five objects in this repository are Argo CD
configuration:

| Name | Kind | Defined in | Source | Destination namespace |
| --- | --- | --- | --- | --- |
| `rise-staging` | Application | `argo-applications.yaml` | git `main`, path `.config/overlays/staging` | `staging` |
| `rise-production` | Application | `argo-applications.yaml` | git `release`, path `.config/overlays/production` | `production` |
| `arc-controller` | Application | `arc/applications.yaml` | Helm chart `gha-runner-scale-set-controller` 0.15.1 (OCI) | `arc-systems` |
| `arc-rise-build` | Application (2 sources) | `arc/applications.yaml` | Helm chart `gha-runner-scale-set` 0.15.1 + values from git `main` | `arc-runners` |
| `arc-helm-charts` | Secret (repository) | `arc/applications.yaml` | registers `ghcr.io/actions/actions-runner-controller-charts` as OCI Helm repo | `argocd` |

All Applications use `syncPolicy.automated` with `prune` and `selfHeal`, and
`CreateNamespace=true`, so nothing needs to be created by hand except the secrets.

### `argo-applications.yaml` is a disaster-recovery copy

The live `rise-staging` and `rise-production` Applications were created in the cluster
directly. `argo-applications.yaml` is kept so they can be recreated after a cluster rebuild:

```bash
kubectl apply -f .config/argo-applications.yaml
```

Before using it, note that it points to the repository over **HTTPS**
(`https://github.com/emiledeloof/rise-dev-group-4.git`). The repository is private and is
registered in Argo CD with its **SSH** URL (`git@github.com:emiledeloof/rise-dev-group-4.git`,
repository secret `repo-1608328438`). Argo CD looks up credentials by exact URL, so with the
HTTPS URL it gets no credentials and fails with
`authentication required: Repository not found`. Change `repoURL` to the SSH URL, or register
the HTTPS URL too, before applying it. `arc/applications.yaml` already uses the SSH URL.

To compare the file with what is live:

```bash
kubectl -n argocd get application rise-production -o yaml | less
```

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

None of these are in git. Each namespace that runs the app needs two secrets:

| Secret | Type | Namespace(s) | Used by | Contents |
| --- | --- | --- | --- | --- |
| `rise-secrets` | Opaque | `staging`, `production` | `envFrom` in `deployment.yaml` | every environment variable the app needs (see below) |
| `regcred` | `kubernetes.io/dockerconfigjson` | `staging`, `production` | `imagePullSecrets` in `deployment.yaml` | Docker Hub login for the private images |
| `arc-github-app` | Opaque | `arc-runners` | ARC scale set | GitHub App ID, installation ID, private key |
| `ghcr-pull` | `kubernetes.io/dockerconfigjson` | `arc-runners` | runner pods | classic PAT with `read:packages` for `ghcr.io/emiledeloof/rise-runner` |

The ARC secrets are explained in [arc/README.md](arc/README.md).

### `rise-secrets`

The keys are the same environment variables the app reads in the Docker deployment.
Ansible in the ops repo already writes them to env files on the prod VM (role `app`):

- `/opt/rise/.env`: production values (database `devops`, production Stripe URLs)
- `/opt/rise/.env-test`: staging values (database `devops-test`, staging Stripe URLs)

| Key | Example / note |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production`, `Staging` for staging (also the `env` label of the logs in Loki) |
| `ConnectionStrings__DatabaseConnection` | `Host=10.11.2.113;Port=5432;Database=devops;Username=devops;Password=…` |
| `Database__MigrateOnStartup` | `true` |
| `Database__Seed` | `false` |
| `Stripe__SecretKey` | Stripe secret key |
| `Stripe__WebhookSecret` | Stripe webhook signing secret |
| `Stripe__SuccessUrl` | `https://<host>/booking/confirmation?session_id={CHECKOUT_SESSION_ID}` |
| `Stripe__CancelUrl` | `https://<host>/payment/cancel` |
| `Loki__Url` | `http://loki.monitoring.svc.cluster.local:3100`; empty turns the Loki sink off (prod VM) |

The env files have the `KEY=value` format `kubectl` expects, so on a machine that has both
the file and cluster access:

```bash
kubectl create secret generic rise-secrets -n production --from-env-file=/opt/rise/.env --dry-run=client -o yaml | kubectl apply -f -
kubectl create secret generic rise-secrets -n staging --from-env-file=/opt/rise/.env-test --dry-run=client -o yaml | kubectl apply -f -
```

The `--dry-run=client -o yaml | kubectl apply` form also updates an existing secret. Pods
read the secret at startup only, so restart the deployment after changing it:

```bash
kubectl rollout restart deployment/rise-server -n production
```

Check the Stripe URLs before you copy the production file. They must point to the host the
users actually use (see [Migration status](#migration-status)).

### `regcred`

```bash
kubectl create secret docker-registry regcred -n production --docker-server=https://index.docker.io/v1/ --docker-username=<docker hub user> --docker-password=<access token>
```

Use a Docker Hub **access token** with read-only scope, not a password. Staging needs the
same secret for the staging image's account.

## How a change reaches the cluster

### Application code (staging)

1. A PR is merged into `main`.
2. `staging.yaml`, job `build-test-env` (ARC runner `rise-build`), builds the `Dockerfile` and
   pushes `gussderuss/rise-staging:<short sha>`.
3. Job `update-manifest` (VM runner `build-server`) sets `newTag: "<short sha>"` in
   `overlays/staging/kustomization.yaml` and pushes the commit
   `ci: deploy <sha> to staging [skip ci]` to `main` with the SSH deploy key in secret
   `STAGING_DEPLOY` (environment `staging`). If `main` moved in the meantime, it rebases and
   retries (3 attempts).
4. Argo CD notices the new commit on `main` and starts a rolling update: one new pod at a time
   (`maxSurge: 1`), and every new pod has to pass its readiness probe before an old pod is
   stopped (`maxUnavailable: 0`).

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
3. `uat.yaml`:
   1. `build` (ARC runner): checks that the tag is on `release`, then builds and pushes
      `emiledeloofhg/devops:X.Y.Z` and `:latest`.
   2. `backup` (VM runner): SSHs to the DB server and makes a labelled backup
      `pre-deploy-X.Y.Z`.
   3. `update-manifest` (VM runner): checks out `release`, sets `newTag: "X.Y.Z"` in
      `overlays/production/kustomization.yaml` and pushes the commit
      `ci: deploy X.Y.Z to production` with the `RELEASE_DEPLOY` SSH key. No workflow
      triggers on pushes to `release`, so this doesn't start another run.
   4. `deploy` (prod VM runner): the old Docker deployment, still active during the migration.
   5. `notify`: posts the result of all jobs to Discord.
4. Argo CD notices the new commit on `release` (it polls git every few minutes, or click
   **Refresh**) and rolls out the new image with the same rolling update as staging.

A green `update-manifest` job means the version is committed, not that the pods run it yet.
Check Argo CD or `kubectl rollout status deployment/rise-server -n production`.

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
| Pods restart, `Startup probe failed` | app needs more than 150 s to start (migrations), or crashes at startup | `kubectl logs --previous`; raise `failureThreshold` of the startup probe |
| Pods `Running` but `0/1` ready | app answers `/` with an error | `kubectl logs`, `kubectl describe pod` (readiness probe events) |
| App logs `no pg_hba.conf entry for host "10.11.x.x"` | the node's IP isn't allowed on the DB server | add the node to the `k3s_cluster` group in the ops repo's `ansible/inventory.yaml` and run Ansible |
| App logs connection timeouts to `10.11.2.113` | DB server firewall or network | `nc -zv 10.11.2.113 5432` from the node |
| Pod `OOMKilled` | uses more than 1 Gi | `kubectl describe pod` (Last State), raise `limits.memory` |
| Pod `Evicted` (ephemeral storage) | logs or temp files over 1 Gi | `kubectl describe pod`, check `/app/Logs` |
| Rollout stuck, old pods keep running | new pods never become ready; by design nothing is lost | `kubectl rollout status`, fix the cause, or revert the change |
| Argo CD `OutOfSync` that doesn't go away | something changes a field that's also in git | Argo CD UI → **Diff** |
| Argo CD `Unknown` / "Failed to load target state" | repository credentials or rendering error | `kubectl -n argocd logs deploy/argocd-repo-server --since=15m` |
| 404 from Traefik | ingress host doesn't match the URL used | `kubectl get ingress -n <ns>` |

## Migration status

Production is being moved from the Docker container on the prod VM (`10.11.2.112`) to the
cluster. Done:

- Base deployment hardened (probes, limits, rolling updates without capacity loss, PDB,
  per-pod log volume).
- Production image pinned in git and updated by the release pipeline.
- Kubernetes nodes allowed on the DB server (inventory group `k3s_cluster` in the ops repo).

Still open before the VM deployment can be switched off:

1. `rise-secrets` and `regcred` in the `production` namespace.
2. **Host and Stripe URLs.** The production ingress uses `kubernetes.bnb1-gent01.vichogent.be`,
   while Ansible's production Stripe URLs use `https://bnb1-gent01.vichogent.be`
   (`app_base_url` in the ops repo). Decide which host production uses, then make the ingress,
   `Stripe__SuccessUrl`, `Stripe__CancelUrl` and the webhook endpoint in the Stripe dashboard
   match it.
3. **HTTPS.** The app ingresses have no TLS section. Traefik serves them on its default
   self-signed certificate at best. cert-manager with Let's Encrypt is the usual fix.
4. After the switch: remove the `deploy` job from `uat.yaml`, retire the `prod-server` runner,
   and remove the Docker deployment from the prod VM in Ansible.

## Known limitations

- The app has no health endpoint. The probes request `/`, which proves the server is up but not
  that the database is reachable.
- `Database__MigrateOnStartup=true` with 3 replicas means every new pod tries to migrate.
  EF Core takes a lock during migrations, so this should be safe, but a migration Job would be
  cleaner. That needs the app to support a "migrate and exit" mode.
- File logs live in a per-pod `emptyDir` and disappear with the pod. Logs that must be kept
  go to Loki in the cluster (`Loki__Url`, see the ops repo's `kubernetes/README.md`).
- The ingress uses both `ingressClassName: traefik` and the deprecated
  `kubernetes.io/ingress.class` annotation. The annotation can be removed.
