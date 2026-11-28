# Deployment

This guide has two parts:

| Part | Where it runs | Affects production? |
| --- | --- | --- |
| [**Part A: Local test deployment**](#part-a-local-test-deployment) (recommended before every release) | Your machine, http://localhost:8080 | No |
| [**Part B: Real deployment**](#part-b-real-deployment) | Kubernetes cluster, via GitHub Actions and Argo CD | **Yes** |

Do Part A first. Only start Part B when the local test works.

---

# Part A: Local test deployment

> Runs only on your machine. Nothing is pushed, published or deployed.

Before every real deployment, run the exact state you are about to release as a production container on your machine. Problems with the Docker image, migrations or production configuration then show up locally instead of on the live server.

## A.1 What the local test deployment is

`docker-compose.local.yml` starts the app the same way production runs it, independent of the development setup:

- **Same image recipe**: the app is built from the same `Dockerfile` as in the pipeline (Release build, `ASPNETCORE_ENVIRONMENT=Production`, plain HTTP on port 8080, non-root user). The image is built locally, not pulled from Docker Hub.
- **Own database**: a separate PostgreSQL container and volume (project `rise-local`). It does not touch your development database (`docker-compose.yml`), and both stacks can run side by side.
- **Startup like production**: migrations are applied on startup (`Database__MigrateOnStartup=true`) without deleting the database, unlike development, which recreates it every time.
- **Seed data**: unlike production, it seeds by default (`APP_SEED=true`). Like production, that is only the static data (roles, `admin@example.com` / `Rise-Admin-2026!`, rooms, extra services, email templates), no demo guests or bookings.
- **Stripe**: without `STRIPE_SECRET_KEY` in `.env` the app starts with a placeholder key and payments fail. Put your Stripe **test** keys in `.env` to test payments.

## A.2 Run it

Prerequisites: Docker Desktop is running and `.env` exists (`cp .env.example .env`, set `POSTGRES_PASSWORD`).

```bash
git checkout main
git pull origin main

docker compose -f docker-compose.local.yml down -v           # start from an empty database
docker compose -f docker-compose.local.yml up -d --build     # build the image and start app + database
docker compose -f docker-compose.local.yml logs -f app       # follow the app logs
```

## A.3 Check it

Open http://localhost:8080 and check at least:

- The app starts and the logs show no errors (migrations applied, seeding finished).
- The home page and search work, also at phone width.
- Logging in as `admin@example.com` works and the admin pages load.
- The booking flow works up to payment (with Stripe test keys, the full payment).
- Whatever was changed since the last release.

Running `down -v` before `up` tests the migrations on an empty database. To also test them on existing data, run `up -d --build` once on the previous release first, then again on the new `main` **without** `down -v`.

## A.4 Clean up

```bash
docker compose -f docker-compose.local.yml down -v   # stop and delete the test database
```

**Everything works?** Continue with Part B. **Something is broken?** Fix it on `main` and repeat Part A.

---

# Part B: Real deployment

> From here on you work on GitHub. Step B.2 deploys to the live site.

## How the pipeline works

Production is deployed by the GitHub Actions workflow `.github/workflows/uat.yaml`. **Only a version tag deploys**; merging into a branch never does.

| Event | What runs |
| --- | --- |
| PR to `main` | `ci`: restore + CVE audit, `dotnet format --verify-no-changes`, Release build with `--warnaserror`, tests |
| Push to `main` | `staging`: image `emiledeloofhg/devops:src-<hash>` (a hash of the source; skipped when it already exists), rollout in the `staging` namespace |
| Push of a tag `vX.Y.Z` | `promote` (retags the staging image of the same source as `emiledeloofhg/devops:X.Y.Z`, no new build) → `backup` (database backup on the DB server) → `update-manifest` → `notify` (Discord) |

Production runs what staging tested: the same image, only with a version tag. So a release must
first have gone through `main` and the staging pipeline; otherwise `promote` fails because the
`src-<hash>` image doesn't exist.

`update-manifest` sets `newTag: "X.Y.Z"` in `.config/overlays/production/kustomization.yaml` and
commits it to `release` as `ci: deploy X.Y.Z to production`. Argo CD (application
`rise-production`) syncs `release`: the `rise-migrate` Job applies the migrations, then a rolling
update replaces the pods. New pods must pass their readiness check before old ones are removed.

Because `update-manifest` commits to `release`, run `git pull` before working on `release` locally.

The workflow file of the **tagged commit** is used, so pipeline changes must be on `main` before you release.

## B.1 Merge `main` into `release`

On GitHub, open a pull request with base `release` and compare `main`. Wait for the `ci` check to pass, then merge with **"Create a merge commit"**.

Do not use **"Squash and merge"**: it creates a commit that only exists on `release`. The two branches then have different histories, and the next `main` → `release` PR runs into conflicts and duplicate changes.

This merge does not deploy anything yet.

## B.2 Tag the release (this deploys)

```bash
git checkout release
git pull origin release
git tag -a v1.0.1 -m "Release 1.0.1"
git push origin v1.0.1
```

Pushing the tag starts the deployment. Versions follow `MAJOR.MINOR.PATCH` (the workflow only reacts to tags matching `v[0-9]+.[0-9]+.[0-9]+*`):

- **PATCH** (`v1.0.1`): bug fixes only
- **MINOR** (`v1.1.0`): new features
- **MAJOR** (`v2.0.0`): breaking changes

List existing versions with `git tag -l` (after `git fetch --tags`).

## B.3 Watch the run

In the repository's **Actions** tab, open the run for the tag. `promote`, `backup` and
`update-manifest` must be green. A green `update-manifest` means the version is committed, not
that it runs yet: Argo CD rolls it out within a few minutes, runs a smoke test (`rise-smoke-test`) and
posts the result to Discord: "✅ rise-production deployed" with the image tag, or "❌ … sync failed".
Check it in Argo CD (`rise-production`) or with
`kubectl rollout status deployment/rise-server -n production`.

## B.4 When something goes wrong

- **Don't move or reuse a published tag.** Fix the problem on `main`, test it again with Part A, then release with the next patch version (e.g. `v1.0.2`).
- **Roll back**: revert the `ci: deploy X.Y.Z to production` commit on `release` (`git revert <sha>` in a PR to `release`). Argo CD rolls back to the previous image. Database migrations are not rolled back; restore the pre-deploy backup if a migration broke the data.
- **Or re-run an older release**: in the Actions tab, open the run of the last working tag and click **Re-run all jobs**. `update-manifest` sets that version again.
- **Pipeline or cluster problems** (runners, Docker Hub, Argo CD, `rise-secrets`): contact the ops team. Operations are documented in [`.config/README.md`](../.config/README.md).
