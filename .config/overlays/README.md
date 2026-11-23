# Overlays

One directory per environment. Each overlay takes `../base` and changes only what differs
between environments. Argo CD deploys one Application per overlay.

| | `staging/` | `production/` |
| --- | --- | --- |
| Argo CD Application | `rise-staging` | `rise-production` |
| Git branch | `main` | `release` |
| Namespace | `staging` | `production` |
| Image | `emiledeloofhg/devops:src-<hash>` | `emiledeloofhg/devops:<version>` |
| Image pull policy | `IfNotPresent` (from base) | `IfNotPresent` (from base) |
| How the image is set | Kustomize `images:` transformer, tag set by `staging.yaml` | Kustomize `images:` transformer, tag set by `uat.yaml` |
| Ingress host | `staging.bnb1-gent01.vichogent.be` | `bnb1-gent01.vichogent.be` |
| Database (via `rise-secrets`) | `devops-test` | `devops` |

Render an overlay:

```bash
kubectl kustomize .config/overlays/production
```

## What each overlay contains

### `staging/`

| File | Purpose |
| --- | --- |
| `kustomization.yaml` | sets `namespace: staging` on every resource, includes the base and the ingress patch, pins the image |
| `namespace.yaml` | creates the `staging` Namespace |
| `patch-ingress.yaml` | replaces the ingress rules with host `staging.bnb1-gent01.vichogent.be` and adds the middleware `staging-maintenance` |

The image is pinned to the build of a commit on `main`:

```yaml
images:
- name: emiledeloofhg/devops
  newTag: "src-330535690c8d"
```

`src-<hash>` is a hash of what goes into the image (`src/`, `Dockerfile`, `.dockerignore`), so
the same source always gets the same tag and is built only once. **Don't edit `newTag` by
hand.** The staging pipeline (`staging.yaml`, job `update-manifest`) sets it after every push to
`main`, with the same `sed` command as production, and commits
`ci: deploy src-<hash> to staging [skip ci]` to `main`. Argo CD then rolls it out.

The bot commit doesn't start the pipeline again: `[skip ci]` in its message and
`paths-ignore: .config/overlays/staging/**` in the trigger both prevent that. A side effect of
`paths-ignore` is that a push changing *only* the staging overlay doesn't build an image
either; Argo CD still applies the manifest change.

Run `git pull` before working on `main` locally, because the pipeline adds a commit after
every merge.

### `production/`

| File | Purpose |
| --- | --- |
| `kustomization.yaml` | sets `namespace: production`, includes the base and the ingress patch, pins the image tag |
| `namespace.yaml` | creates the `production` Namespace |
| `patch-ingress.yaml` | replaces the ingress rules with host `bnb1-gent01.vichogent.be` and adds the middleware `production-maintenance` |

The image tag is pinned:

```yaml
images:
- name: emiledeloofhg/devops
  newTag: "1.0.1"
```

Kustomize replaces the tag of every container whose image is `emiledeloofhg/devops`, so the
base's `emiledeloofhg/devops:placeholder` becomes `emiledeloofhg/devops:1.0.1`.

**Don't edit `newTag` by hand for normal releases.** The release pipeline (`uat.yaml`, job
`update-manifest`) does it:

1. A tag `vX.Y.Z` is pushed on `release`.
2. After the staging image of that source is retagged as `X.Y.Z` (job `promote`) and the
   database backup succeeded, the job checks out `release`
   and runs
   ```bash
   sed -i -E "s/^([[:space:]]*newTag:).*/\1 \"X.Y.Z\"/" .config/overlays/production/kustomization.yaml
   ```
3. It commits `ci: deploy X.Y.Z to production` to `release` and pushes it.
4. Argo CD syncs `release` and rolls out the new image.

The `sed` command expects exactly one `newTag:` line in this file. Keep it that way, or the
job changes the wrong line. The job fails if the result doesn't contain the new tag.

Because this commit only exists on `release`, run `git pull` before working on `release`
locally. It doesn't cause conflicts when `main` is merged into `release` later, as long as
nobody edits the `newTag` line on `main`.

## Rolling back staging

Revert the `ci: deploy src-<hash> to staging` commit on `main` (through a PR if `main` is
protected). Argo CD rolls back to the previous build. The next merge into `main` deploys the
newest build again.

## Rolling back production

Revert the deploy commit on `release`:

```bash
git switch release && git pull
git log --oneline -- .config/overlays/production/kustomization.yaml
git revert <sha of "ci: deploy X.Y.Z to production">
```

Push it through a PR to `release` (or directly if branch protection allows). Argo CD then
rolls back to the previous image.

- The rollback only changes the image. Database migrations of the newer version stay applied.
  If a migration broke data, restore the `pre-deploy-X.Y.Z` backup made by the pipeline.
- Re-running the pipeline of an older tag also works: `update-manifest` then sets the older
  version again.
- `kubectl rollout undo` and `kubectl set image` don't work for long: Argo CD's self-heal puts
  the version from git back within minutes.

## Patches: how they work

Both `patch-ingress.yaml` files are strategic-merge patches. A patch is matched to its target
by `apiVersion`, `kind` and `metadata.name`, so the name must be exactly `rise-server-ingress`
(or `rise-server` for the Deployment). Lists are handled differently:

- `containers` is merged **by name**: a patch only needs `name: rise-server` and the fields it
  changes.
- Ingress `rules` has no merge key, so the patch **replaces the whole list**. That's why
  `patch-ingress.yaml` repeats the complete rule including the backend, not only the host.

## Adding an environment

For example a `uat` environment:

1. Copy `staging/` to `uat/` and change `namespace:` in `kustomization.yaml`, the Namespace
   name in `namespace.yaml`, and in `patch-ingress.yaml` the host and the middleware
   (`uat-maintenance@kubernetescrd`, it starts with the namespace).
2. Set the image tag with `images:`, and a pipeline that updates it if needed.
3. Add a DNS record for the host pointing to the cluster.
4. Add the namespace and an env file to `k8s_secrets` in the ops repo
   (`ansible/group_vars/k3s_server/vars.yaml`) so Ansible creates `rise-secrets`, with a database
   of its own; create `regcred` by hand.
5. Add a list entry (`env: uat`, `branch: <branch>`) to the ApplicationSet in the ops repo
   (`kubernetes/rise-applications.yaml`). The folder name must match the namespace. The ops
   repo's Traefik recording rules (and so the HTTP alerts and the "Rise HTTP" dashboard) only
   match `staging` and `production`; extend their regex in `kubernetes/monitoring.yaml` too.
6. Check that the nodes can reach the database (the ops repo's `db_allowed_clients`, generated from the inventory group `k3s_cluster`, covers the
   existing databases only if you reuse `devops`/`devops-test`; a new database needs a
   `pg_hba.conf` rule too).

## Differences that are easy to miss

- Staging and production run the **same** probes, limits and replica count (from the base).
  Staging is a real test of the production setup, but it also uses the same capacity.
- Both environments use the same database **server**; only the database name differs.
- Production's `imagePullPolicy` is `IfNotPresent`. Never push a different image under an
  existing version tag: nodes that already have the tag keep the old image.
