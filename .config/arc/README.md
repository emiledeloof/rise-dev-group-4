# Actions Runner Controller (ARC)

Ephemeral GitHub Actions runners in the Kubernetes cluster, managed by Argo CD.
Each job gets a fresh pod that is deleted afterwards. Nothing piles up between jobs,
and the runners scale to zero when idle.

| File | Purpose |
| --- | --- |
| `applications.yaml` | Argo CD: OCI chart repository, `arc-controller` and `arc-rise-build` Applications |
| `values-rise-build.yaml` | Helm values of the `rise-build` scale set (repo URL, scaling, pod template) |
| `runner/Dockerfile` | Runner image: official `actions-runner` + .NET 10 SDK + python3 |
| `../../.github/workflows/runner-image.yaml` | Builds and pushes the runner image to GHCR (runs on the VM runner) |
| `../../.github/workflows/arc-smoke.yaml` | Manual test job on `runs-on: rise-build` |

Chart version: **0.15.1** (controller and scale set must use the same version).
Requires Kubernetes **1.29+**: the Docker daemon runs as a native sidecar container.

## How it works

```
GitHub ◀── long-poll ── listener pod (arc-systems)
                              │ creates/deletes
                              ▼
               runner pod (arc-runners), 1 job, then deleted
               ├─ runner   (rise-runner image, runs the job)
               └─ dind     (privileged Docker daemon for image builds)
```

## Setup (once)

### 1. Create a GitHub App

On the account that owns the repo: **Settings → Developer settings → GitHub Apps → New GitHub App**.

- Webhook: disabled (not needed).
- Repository permissions: **Administration: Read and write**, **Metadata: Read-only**.
- After creating it, note the **App ID**, generate a **private key** (`.pem`), and
  **install** the app on `rise-dev-group-4` only. The installation ID is the number at the
  end of the installation's URL.

### 2. Create the credentials Secret

```bash
kubectl create namespace arc-runners
kubectl create secret generic arc-github-app -n arc-runners \
  --from-literal=github_app_id=<app id> \
  --from-literal=github_app_installation_id=<installation id> \
  --from-file=github_app_private_key=<path to .pem>
```

Like `rise-secrets`, this Secret is not in git. Delete the `.pem` from your machine
afterwards, or keep it in a password manager.

### 3. Build the runner image

Run **Build ARC runner image** from the Actions tab. It also runs automatically when
`runner/Dockerfile` changes on `main`. It pushes `ghcr.io/emiledeloof/rise-runner:<runner version>`.

The package is private, so the runner pods need a pull Secret (`ghcr-pull`, referenced in
`template.spec.imagePullSecrets` in `values-rise-build.yaml`):

1. Create a **classic** personal access token (**Settings → Developer settings → Personal
   access tokens → Tokens (classic)**) with only the **`read:packages`** scope and an
   expiry date. The container registry doesn't accept fine-grained tokens.
2. Create the Secret in the runner namespace:

   ```bash
   kubectl create secret docker-registry ghcr-pull -n arc-runners \
     --docker-server=ghcr.io \
     --docker-username=<github username> \
     --docker-password=<token>
   ```

When the token expires, runner pods fail with `ImagePullBackOff`. Create a new token and
replace the Secret (add `--dry-run=client -o yaml | kubectl apply -f -` to the command above).

### 4. Deploy ARC

```bash
kubectl apply -f .config/arc/applications.yaml
```

Check it:

```bash
kubectl get applications -n argocd arc-controller arc-rise-build
kubectl get pods -n arc-systems        # controller + rise-build listener
kubectl get autoscalingrunnerset -n arc-runners
```

The repo's **Settings → Actions → Runners** page now lists the scale set `rise-build`.

### 5. Smoke test

Run **ARC runner smoke test** from the Actions tab. A runner pod should appear
(`kubectl get pods -n arc-runners -w`), print the .NET/Docker versions, build the
solution and disappear.

## Moving workflows to ARC

Change `runs-on` to the scale set name. Scale sets don't use the `[self-hosted, label]` arrays:

```yaml
runs-on: rise-build      # was: [self-hosted, build-server]
```

| Workflow / job | Move? |
| --- | --- |
| `ci.yaml` | Yes |
| `staging.yaml` → `build-test-env` | Yes |
| `uat.yaml` → `build` | Yes |
| `notify.yaml` | Yes (python3 is in the image) |
| `runner-image.yaml` | No: it must work when ARC is down |
| `staging.yaml` → `deploy-test-env` (`kubectl`) | Later: needs a ServiceAccount with RBAC on the `staging` namespace instead of a kubeconfig |
| `uat.yaml` → `backup`, `deploy` | No: they need SSH keys or must run on the prod VM |

Keep at least one VM runner (`build-server`). If the cluster is down, CI can't be used to fix it.

## Maintenance

- **Runner version**: when a new [actions/runner release](https://github.com/actions/runner/releases)
  is out, bump `ARG RUNNER_VERSION` in `runner/Dockerfile`, let the image build, then update
  both image tags in `values-rise-build.yaml`. GitHub stops accepting runners that are too old.
- **Chart version**: bump `targetRevision` of both Applications together and read the
  [ARC release notes](https://github.com/actions/actions-runner-controller/releases) first.
- **Capacity**: each runner pod requests 750m CPU / 2 Gi memory and can use up to 8 Gi (4 Gi runner, 4 Gi dind) plus up to 15 Gi disk for Docker.
  `maxRunners: 2` caps the total. Lower it if the cluster is small.

## Choosing the nodes

Runner pods only run on nodes with the label `rise.dev/ci-runner=true`
(`template.spec.nodeSelector` in `values-rise-build.yaml`). Label the node(s) **before**
deploying this, otherwise runner pods stay `Pending`:

```bash
kubectl get nodes --show-labels
kubectl label node <node name> rise.dev/ci-runner=true
```

Move the runners by removing the label from one node (`kubectl label node <node> rise.dev/ci-runner-`)
and adding it to another. Running pods are not moved; the next job uses the new node.

To keep the app pods **off** the CI node as well, also taint it and give the runner pods
a matching toleration:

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

The taint only affects new pods (`NoSchedule`); Rise pods already on that node stay until
they are rescheduled.
- **Caches**: every job starts empty (no NuGet or Docker layer cache). If builds get slow,
  add `actions/cache` for `~/.nuget/packages`, or `cache-from/cache-to: type=registry` to
  docker/build-push-action.

## Security

- The `dind` sidecar runs **privileged**. A job can escape to the node through it. That is
  acceptable here because only workflows from this repo run on it.
- If the repo is public, set **Settings → Actions → General → Fork pull request workflows**
  to require approval, so pull requests from forks can't run code in the cluster.
- The GitHub App can only manage runners of this one repository.
