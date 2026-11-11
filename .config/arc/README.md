# Actions Runner Controller (ARC)

GitHub Actions runners that run as pods in the Kubernetes cluster, managed by Argo CD.
Every job gets a fresh pod that is deleted when the job ends: nothing piles up between jobs
(workspaces, Docker images, NuGet caches), and when nothing is queued no runner pods exist.

There are two scale sets. Workflows choose one with `runs-on`:

| Scale set | `runs-on` | For | Docker | Cluster permissions |
| --- | --- | --- | --- | --- |
| `rise-build` | `rise-build` | CI, image builds, smoke test | yes (dind sidecar) | none |
| `rise-deploy` | `rise-deploy` | staging rollout, release manifest, notifications | no | restart the staging deployment only |

| File | Purpose |
| --- | --- |
| `applications.yaml` | Argo CD: the OCI chart repository and the Applications `arc-controller`, `arc-rise-build` and `arc-rise-deploy` |
| `values-rise-build.yaml` | Helm values of the `rise-build` scale set: GitHub repo, scaling, node, pod template |
| `values-rise-deploy.yaml` | Helm values of the `rise-deploy` scale set: small pod without Docker, ServiceAccount `rise-deployer` |
| `rise-deploy-rbac/rbac.yaml` | ServiceAccount `rise-deployer` and its Role/RoleBinding in `staging` |
| `runner/Dockerfile` | runner image for both: official `actions-runner` + .NET 10 SDK + python3 + openssh-client + kubectl |
| `../../.github/workflows/runner-image.yaml` | builds and pushes the runner image to GHCR (on the VM runner) |
| `../../.github/workflows/arc-smoke.yaml` | manual test job on `rise-build` |

Versions: chart **0.15.1** (controller and scale set must always use the same version),
runner **2.338.2**, Docker-in-Docker **29**. Requires Kubernetes **1.29+**, because the Docker
daemon runs as a native sidecar container.

## How it works

```
                         GitHub Actions service
                                ▲   │ "job queued for rise-build"
                       long-poll│   ▼
┌──────────────── arc-systems ──┴──────────────────────┐
│ arc-controller-gha-rs-controller   (controller manager, one for all scale sets)
│ rise-build-…-listener              (one per scale set, asks GitHub for jobs)
└──────────────────────────────┬───────────────────────┘
                               │ creates / deletes EphemeralRunner pods
┌──────────────── arc-runners ─▼───────────────────────┐
│ rise-build-xxxxx-runner-yyyyy   (only on nodes labelled rise.dev/ci-runner=true)
│ ├─ init-dind-externals  copies the runner's externals to a shared volume, then exits
│ ├─ dind                 Docker daemon (native sidecar, privileged)
│ └─ runner               registers with GitHub, runs exactly one job, exits
└──────────────────────────────────────────────────────┘
```

1. A workflow job with `runs-on: rise-build` is queued.
2. The listener sees it and asks the controller for a runner (as long as fewer than
   `maxRunners` exist).
3. The controller creates an `EphemeralRunner` with a pod from the template in
   `values-rise-build.yaml`. The runner registers just-in-time with GitHub and gets the job.
4. When the job ends, the runner exits and the controller deletes the pod with all its
   volumes.

Kubernetes objects ARC creates (useful with `kubectl get`):

| Kind | Namespace | Name |
| --- | --- | --- |
| `AutoscalingRunnerSet` | `arc-runners` | `rise-build` |
| `AutoscalingListener` | `arc-systems` | `rise-build-…-listener` |
| `EphemeralRunnerSet` | `arc-runners` | `rise-build-…` |
| `EphemeralRunner` | `arc-runners` | one per running job |

## The runner pod

### Containers

| Container | Image | Role | Requests | Limits |
| --- | --- | --- | --- | --- |
| `init-dind-externals` | `ghcr.io/emiledeloof/rise-runner:2.338.2` | init container: copies `/home/runner/externals` so container actions can use them | none | none |
| `dind` | `docker:29-dind` | Docker daemon; **image builds run here** | 250m CPU, 1 Gi | 4 Gi |
| `runner` | `ghcr.io/emiledeloof/rise-runner:2.338.2` | the job's steps (`dotnet build/test`, scripts, actions) | 500m CPU, 1 Gi | 4 Gi |

Per pod that's 750m CPU and 2 Gi memory reserved, up to 8 Gi memory used. With
`maxRunners: 2` the scale set never uses more than 16 Gi.

Which container needs the memory depends on the job:

- `ci.yaml` runs `dotnet restore/build/test` directly in the **runner** container.
- `docker/build-push-action` (staging and release image builds) sends the build to the
  Docker daemon, so the `Dockerfile`'s `dotnet restore` and `dotnet publish` run in **dind**.

### Volumes

| Volume | Mounted in | Purpose |
| --- | --- | --- |
| `work` (emptyDir) | runner, dind at `/home/runner/_work` | checkout and workspace; the same path in both, so `docker build .` finds the files |
| `dind-sock` (emptyDir) | runner, dind at `/var/run` | the Docker socket; `DOCKER_HOST=unix:///var/run/docker.sock` in the runner |
| `dind-externals` (emptyDir) | init, dind | runner externals (node etc.) for container actions |
| `dind-storage` (emptyDir, 15 Gi) | dind at `/var/lib/docker` | Docker images, layers and build cache |

`dind-storage` matters: without it `/var/lib/docker` lives on the container's own overlay
filesystem, where Docker can't use the `overlay2` driver and copies every layer in full.

### Startup order

1. `init-dind-externals` runs and exits.
2. `dind` starts as a native sidecar (`restartPolicy: Always` in `initContainers`). Its
   startup probe runs `docker info` every 5 s for up to 2 minutes.
3. `runner` starts once dind is up, and additionally waits up to 120 s for the socket
   (`RUNNER_WAIT_FOR_DOCKER_IN_SECONDS`).

Because dind is a native sidecar, Kubernetes stops it automatically when the runner
container exits, so the pod completes instead of hanging.

### Why the pod template is written out

`containerMode: dind` in the chart would generate the same pod, but then the chart's
template can't be changed: no custom image, no resources, no extra volumes. So `containerMode`
is left empty and the full dind template (copied from the chart's own `values.yaml`) is in
`values-rise-build.yaml`. When upgrading the chart, compare it with the new chart's dind
template.

### Networking and MTU

k3s' pod network (flannel VXLAN) has an MTU of **1450**. Anything inside the pod that uses
1500 can send packets that are too large: small requests work, but large TLS transfers
(NuGet, Docker Hub) hang without an error. Two places are configured for this:

| Where | Setting | Covers |
| --- | --- | --- |
| `values-rise-build.yaml`, dind args | `--mtu=1400` | containers started with `docker run` in jobs |
| `staging.yaml`, `uat.yaml` build steps | `driver-opts: network=host`, `buildkitd-flags: --allow-insecure-entitlement network.host`, `network: host` | `RUN` steps of image builds |

The second one is needed because `docker/setup-buildx-action` starts its own BuildKit
container, and BuildKit gives `RUN` steps a network of its own with MTU 1500, ignoring
dockerd's `--mtu`. With `network=host`, BuildKit and its `RUN` steps use the dind
container's network, which is the pod's network with the correct MTU. "Host" here means the
dind sidecar inside the runner pod, not the Kubernetes node.

**Any new workflow that builds images on `rise-build` needs the same three settings.**

## Which workflows use which runner

| Workflow / job | Runner | Why |
| --- | --- | --- |
| `ci.yaml` → `ci` | `rise-build` | .NET SDK in the runner image |
| `staging.yaml` → `build-test-env` | `rise-build` | image build in dind |
| `uat.yaml` → `build` | `rise-build` | image build in dind |
| `arc-smoke.yaml` | `rise-build` | test job for these runners |
| `staging.yaml` → `deploy-test-env` | `rise-deploy` | `kubectl rollout restart` + `rollout status` with the pod's ServiceAccount |
| `uat.yaml` → `update-manifest` | `rise-deploy` | git push over SSH with the release deploy key |
| `notify.yaml` | `rise-deploy` | python3 + curl |
| `uat.yaml` → `backup` | VM `[self-hosted, build-server]` | the DB server only accepts the backup key from `10.11.2.114` (see below) |
| `uat.yaml` → `deploy` | VM `[self-hosted, prod-server]` | must run on the prod VM (Docker deployment); goes away after the cutover |
| `runner-image.yaml` | VM `[self-hosted, build-server]` | must work when ARC is down, and builds the image ARC needs |

Keep at least one VM runner. If the cluster is down, CI on ARC is down too, and you can't use
it to fix the cluster.

## The `rise-deploy` scale set

Deploy jobs need things build jobs shouldn't have: permissions in the cluster and the release
deploy key. They get their own scale set so that a pull request build on `rise-build` can never
use those.

```
job "deploy-test-env" (runs-on: rise-deploy)
  └ runner pod, ServiceAccount rise-deployer (token mounted by Kubernetes)
      └ kubectl rollout restart deployment/rise-server -n staging
          └ https://kubernetes.default.svc (in-cluster API address, found automatically)
              └ RBAC: RoleBinding rise-deployer-rollout → Role rise-rollout (staging)
```

### How kubectl authenticates

A pod with `automountServiceAccountToken: true` gets its ServiceAccount's token, the cluster's
CA certificate and the API address (`KUBERNETES_SERVICE_HOST`). Without a kubeconfig, kubectl
uses those automatically ("in-cluster config"). So the VM runner's kubeconfig, which usually
has admin rights, isn't needed any more.

### What it may do

`rise-deploy-rbac/rbac.yaml`:

| Object | Namespace | Contents |
| --- | --- | --- |
| ServiceAccount `rise-deployer` | `arc-runners` | identity of the runner pods |
| Role `rise-rollout` | `staging` | `get`, `list`, `watch`, `patch` on `deployments` named `rise-server` |
| RoleBinding `rise-deployer-rollout` | `staging` | grants that Role to `rise-deployer` |

That's exactly what `kubectl rollout restart` (read, then patch the pod template) and
`kubectl rollout status` (watch the Deployment) need. Nothing in `production`: production is
deployed by Argo CD from git. Test the permissions:

```bash
kubectl auth can-i patch deployment/rise-server -n staging --as=system:serviceaccount:arc-runners:rise-deployer   # yes
kubectl auth can-i patch deployment/rise-server -n production --as=system:serviceaccount:arc-runners:rise-deployer   # no
kubectl auth can-i delete pods -n staging --as=system:serviceaccount:arc-runners:rise-deployer   # no
```

A new kubectl command in a deploy job may need another verb or resource. Add it to the Role,
as narrowly as possible, rather than giving the ServiceAccount broad rights.

### The pod

Only the `runner` container: no Docker-in-Docker, no extra volumes. It requests 100m CPU and
256 Mi memory (limit 1 Gi, 2 Gi disk). `minRunners: 0` and `maxRunners: 1`: no idle pod, and
deploy jobs run one at a time. The first deploy job therefore waits for a pod to start. It
uses the same node label as `rise-build`, where the runner image is already cached.

### Moving the backup job too

`backup` SSHs to the DB server with a key that `authorized_keys` only accepts from the build
server (`from="10.11.2.114"`, role `postgres_backup` in the ops repo). From a pod, the
connection comes from the IP of whichever node runs the pod. To move it:

1. allow the k3s node IPs in `pg_backup_trigger_from` (ops repo), and
2. change `runs-on` to `rise-deploy`.

That widens where the key is accepted from, from one machine to every node, so it's a
trade-off rather than a free move. The key can still only start a backup (`restrict`,
`command=`).

## Setup from scratch

Needed once per cluster, or after a rebuild.

### 1. GitHub App

On the account that owns the repo: **Settings → Developer settings → GitHub Apps →
New GitHub App**.

| Field | Value |
| --- | --- |
| Homepage URL | `https://github.com/emiledeloof/rise-dev-group-4` (not used by ARC) |
| Webhook | **Active** unticked |
| Repository permissions | **Administration: Read and write**, **Metadata: Read-only** |
| Where can it be installed | Only on this account |

Then note the **App ID**, generate a **private key** (`.pem`), and **install** the app on
`rise-dev-group-4` only. The installation ID is the number at the end of the installation's URL.

### 2. Credentials Secret

```bash
kubectl create namespace arc-runners
kubectl create secret generic arc-github-app -n arc-runners \
  --from-literal=github_app_id=<app id> \
  --from-literal=github_app_installation_id=<installation id> \
  --from-file=github_app_private_key=<path to .pem>
```

Delete the `.pem` afterwards, or keep it in a password manager.

### 3. Runner image and pull Secret

Run **Build ARC runner image** from the Actions tab. It also runs on every push to `main`
that changes `runner/Dockerfile`, and pushes
`ghcr.io/emiledeloof/rise-runner:<runner version>` and `:<runner version>-<sha>`.

The package is private, so the pods need a pull Secret:

1. Create a **classic** personal access token with only the **`read:packages`** scope and an
   expiry date. GitHub's container registry doesn't accept fine-grained tokens.
2. Create the Secret:
   ```bash
   kubectl create secret docker-registry ghcr-pull -n arc-runners \
     --docker-server=ghcr.io \
     --docker-username=<github username> \
     --docker-password=<token>
   ```

When the token expires, runner pods fail with `ImagePullBackOff`. Create a new token and
replace the Secret (append `--dry-run=client -o yaml | kubectl apply -f -`).

### 4. Label the runner node

Runner pods only run on nodes with `rise.dev/ci-runner=true`. Pick a node with enough free
memory (see [Capacity](#capacity)):

```bash
kubectl get nodes --show-labels
kubectl label node <node name> rise.dev/ci-runner=true
```

### 5. Deploy

```bash
kubectl apply -f .config/arc/applications.yaml
```

Argo CD then installs the controller and both scale sets. `arc-rise-build` and
`arc-rise-deploy` read their values (and `rise-deploy-rbac/`) from `main`, so those files must
be on `main` first. `arc-rise-deploy` also needs the `staging` namespace to exist (created by
`rise-staging`); until then its RBAC sync retries.

Check:

```bash
kubectl get applications -n argocd arc-controller arc-rise-build arc-rise-deploy
kubectl get pods -n arc-systems                    # controller + one listener per scale set, all Running
kubectl get autoscalingrunnerset -n arc-runners    # rise-build and rise-deploy
```

The repo's **Settings → Actions → Runners** page lists the scale sets `rise-build` and
`rise-deploy`.

### Rollout order when adding `rise-deploy` to an existing setup

The workflows only work on `rise-deploy` once the scale set exists **and** the runner image
contains kubectl and the SSH client. In order:

1. Merge the `runner/Dockerfile` change; **Build ARC runner image** pushes the new image.
2. Merge `values-rise-deploy.yaml`, `rise-deploy-rbac/` and the new Application in
   `applications.yaml`, then `kubectl apply -f .config/arc/applications.yaml`.
3. Check the scale set is listed in GitHub and the `auth can-i` tests pass
   (see [The `rise-deploy` scale set](#the-rise-deploy-scale-set)).
4. Only then merge the `runs-on: rise-deploy` changes in `staging.yaml`, `uat.yaml` and
   `notify.yaml`.

If everything is merged at once, the first staging deploy may wait for a runner, or fail with
`kubectl: command not found` while the old image is still in use.

### 6. Smoke test

Run **ARC runner smoke test** from the Actions tab and watch the pod:

```bash
kubectl get pods -n arc-runners -w
```

It prints the .NET, Python, Git and Docker versions, runs `hello-world` in Docker and builds
the solution.

## Argo CD details

`applications.yaml` contains three objects:

1. **Secret `arc-helm-charts`** in `argocd`: registers `ghcr.io/actions/actions-runner-controller-charts`
   as a Helm repository with `enableOCI: "true"`. It's public, so there are no credentials.
2. **Application `arc-controller`**: chart `gha-runner-scale-set-controller` into `arc-systems`.
   `ServerSideApply=true` is required because ARC's CRDs are too large for the
   `last-applied-configuration` annotation of client-side apply.
3. **Application `arc-rise-build`**: a multi-source Application. Source 1 is the chart
   `gha-runner-scale-set`; source 2 is this git repository (`ref: values`), so source 1 can
   read `$values/.config/arc/values-rise-build.yaml`.
   - The git source must use the SSH URL `git@github.com:emiledeloof/rise-dev-group-4.git`,
     because that's how the private repo is registered in Argo CD. With the HTTPS URL Argo CD
     finds no credentials ("Repository not found").
   - `SkipDryRunOnMissingResource=true` and the `retry` block cover the first sync, when the
     `AutoscalingRunnerSet` CRD from `arc-controller` may not exist yet.

In Argo CD's repoURL the OCI registry is written **without** `oci://`.

### `controllerServiceAccount`

The scale set chart normally finds the controller with Helm's `lookup` function. Argo CD
renders charts with `helm template`, which has no cluster access, so `lookup` returns nothing
and rendering fails with *No gha-rs-controller deployment found*. The values therefore name
the controller's ServiceAccount explicitly:

```yaml
controllerServiceAccount:
  namespace: arc-systems
  name: arc-controller-gha-rs-controller   # <release name>-gha-rs-controller
```

The release name is the Argo CD Application name. If you rename `arc-controller`, change this
too. Check with `kubectl get sa -n arc-systems`.

## Choosing the nodes

`template.spec.nodeSelector` limits runner pods to nodes labelled `rise.dev/ci-runner=true`.
Without such a node the pods stay `Pending` and jobs wait.

Move the runners by moving the label:

```bash
kubectl label node <old node> rise.dev/ci-runner-
kubectl label node <new node> rise.dev/ci-runner=true
```

Running pods aren't moved; the next job uses the new node.

To also keep the app pods **off** the CI node, taint it and let only the runners tolerate it:

```bash
kubectl taint node <node name> rise.dev/ci-runner=true:NoSchedule
```

```yaml
# values-rise-build.yaml, under template.spec
tolerations:
  - key: rise.dev/ci-runner
    operator: Equal
    value: "true"
    effect: NoSchedule
```

`NoSchedule` only affects new pods. Rise pods already on that node stay until they're
rescheduled. The Rise deployment spreads its replicas over nodes, so with fewer nodes left
for the app, more replicas share a node.

## Capacity

- One runner pod reserves 750m CPU and 2 Gi memory and may use up to 8 Gi memory and 15 Gi disk
  for Docker, plus the workspace.
- `maxRunners: 2`: at most two jobs run at once across CI, staging, release and smoke tests.
  Others wait in the queue ("Waiting for a runner").
- `minRunners: 0`: no pods while idle, so the first job waits for a pod to start (image pull
  plus Docker startup, usually under a minute).
- Every job starts with empty caches: no NuGet packages and no Docker layers. If builds get
  too slow, add `actions/cache` for `~/.nuget/packages`, or
  `cache-from`/`cache-to: type=registry` to `docker/build-push-action`.

## Maintenance

- **Runner version**: when a new [actions/runner release](https://github.com/actions/runner/releases)
  is out, bump `ARG RUNNER_VERSION` in `runner/Dockerfile`, let the image build, then change
  **both** image tags in `values-rise-build.yaml` (init container and runner). GitHub stops
  accepting runners that are too old.
- **Chart version**: bump `targetRevision` of both Applications together, read the
  [ARC release notes](https://github.com/actions/actions-runner-controller/releases), and
  compare the dind template with the new chart's `values.yaml`. Then `kubectl apply -f
  .config/arc/applications.yaml` (this file isn't synced by Argo CD itself).
- **Values changes** (`values-rise-build.yaml`) are synced by Argo CD from `main`. Running jobs
  keep their pod; new jobs get the new template.
- **Tokens**: the `ghcr-pull` token expires. Put the expiry date in your calendar.

## Troubleshooting

| Symptom | Cause | Check / fix |
| --- | --- | --- |
| Job stays "Waiting for a runner" | no listener, `maxRunners` reached, or pods `Pending` | `kubectl get pods -n arc-systems`, `kubectl get pods -n arc-runners` |
| Runner pods `Pending` | no node with `rise.dev/ci-runner=true`, or not enough free memory there | `kubectl describe pod -n arc-runners <pod>` (Events) |
| Runner pods `ImagePullBackOff` | `ghcr-pull` missing or token expired | `kubectl describe pod`, recreate the Secret |
| `arc-rise-build` "Repository not found" | git source uses HTTPS instead of the registered SSH URL | `repoURL` in `applications.yaml` |
| `arc-rise-build` "No gha-rs-controller deployment found" | `controllerServiceAccount` missing or wrong name | `kubectl get sa -n arc-systems` |
| Build hangs at `dotnet restore` or another download | MTU: the build doesn't use the pod network | the three `network=host` settings in the workflow, see [Networking and MTU](#networking-and-mtu) |
| Pod `Error`, container `OOMKilled` | dind or runner over 4 Gi | `kubectl describe pod` → Last State; raise the limit of that container |
| Pod `Evicted` (disk) | Docker data over 15 Gi or node disk full | `kubectl describe pod`; raise `sizeLimit` of `dind-storage` |
| `Cannot connect to the Docker daemon` | dind didn't start in time | `kubectl logs -n arc-runners <pod> -c dind` |

Runner pods are deleted when a job fails, so run these commands while the job is still
running. Useful during a hanging job:

```bash
kubectl logs -n arc-runners <pod> -c runner
kubectl logs -n arc-runners <pod> -c dind
kubectl exec -n arc-runners <pod> -c dind -- docker ps
kubectl exec -n arc-runners <pod> -c dind -- docker run --rm alpine wget -qO- https://api.nuget.org/v3/index.json
```

The last command tests the network from a container: if it returns JSON, the pod's network
works and the problem is inside the build.

Controller and listener logs:

```bash
kubectl get pods -n arc-systems                 # controller pod and the rise-build-…-listener pod
kubectl logs -n arc-systems <controller pod>
kubectl logs -n arc-systems <listener pod>
```

## Security

- The `dind` sidecar runs **privileged**. A job can take over the node through it. That's
  acceptable because only workflows from this repository run on `rise-build`, but it's a
  reason to keep the runners on a dedicated node (taint above).
- If the repository is ever made public, set **Settings → Actions → General → Fork pull
  request workflows** to require approval, so pull requests from forks can't run code in the
  cluster.
- The GitHub App can only manage runners of this one repository.
- `--allow-insecure-entitlement network.host` lets builds use the dind container's network.
  It gives them no access beyond what the job already has in the pod.
- `rise-build` pods use a ServiceAccount without permissions in the cluster. Only
  `rise-deploy` pods use `rise-deployer`, which may restart the staging deployment and nothing
  else.
- Any workflow in this repository can choose `runs-on: rise-deploy`, also on a feature
  branch. Scale sets can't be limited to branches for a personal-account repository (runner
  groups are an organisation feature). That's why the Role is this narrow: the worst such a
  job can do is restart staging. Secrets like the release deploy key stay protected by the
  `uat` environment's tag rule, not by the runner.
- `rise-build` and `rise-deploy` pods share a node. A privileged dind job can in principle read
  other pods' files on that node, including a running deploy pod's token. With the Role above
  that still only allows a staging restart; keep it that way, or put `rise-deploy` on a
  different node.
