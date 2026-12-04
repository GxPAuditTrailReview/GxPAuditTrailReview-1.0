# Build Docker Hub images from source code

This page explains how to have Docker Hub build the four GxP Audit Trail images **from the source code** and publish them to the public repository [`adrkrz/gxpaudittrailreview`](https://hub.docker.com/r/adrkrz/gxpaudittrailreview). Docker Hub does the building, so nothing is built on your machine. For how users run the published images, see [Run docker compose locally](Run%20docker%20compose%20locally.md), section "Run from Docker Hub".

## Read this first

Docker Hub's feature for building from source is called **Automated Builds** (the repository's **Builds** tab). Three things limit it for this project:

| Constraint | What it means here |
|---|---|
| Only **GitHub** and **Bitbucket** are supported source providers | This repository lives in **Azure DevOps** (`dev.azure.com/AxteonSoftware/AuditTrailReview`). Docker Hub cannot read it directly. A GitHub (or Bitbucket) mirror is needed, see step 2 |
| A paid plan is needed: **Docker Pro, Team or Business** | A free personal account has no Builds tab |
| **Deprecated.** Docker will fully retire Automated Builds on **1 April 2027** | Builds set up this way will stop working on that date. Docker recommends building in CI and pushing to Docker Hub instead (section "Alternative" below) |

Use Automated Builds only if you accept all three. Otherwise use one of the alternatives at the end of this page: an Azure Pipeline that builds from the same code (recommended, no mirror, no expiry date) or the local `docker/publish-images.ps1` script.

## What gets built

One Docker Hub repository holds all four components. The component is part of the tag:

| Component | Dockerfile (from the repository root) | Tags |
|---|---|---|
| WebApp | `AuditTrailReview.WebApp/Dockerfile` | `webapp-<version>`, `webapp-latest` |
| Integration Hub API | `AuditTrailReview.IntegrationHub.API/Dockerfile` | `api-<version>`, `api-latest` |
| MCP server | `AuditTrailReview.McpServer/Dockerfile` | `mcp-<version>`, `mcp-latest` |
| Worker Service | `AuditTrailReview.IntegrationHub.WorkerService/Dockerfile` | `worker-<version>`, `worker-latest` |

The **build context must be the repository root** (`/`), because every Dockerfile copies the shared projects (`Engine`, `Database`, `Model`) from it. If the context is left blank, Docker Hub uses the Dockerfile's own folder and the build fails at those `COPY` steps.

The images contain no secrets. The root `.dockerignore` excludes `.env`, `bin`, `obj` and `.git`, and every credential (`ENCRYPTION_KEY`, database password, seed admin) comes from `.env` at run time. Do not add secrets as Docker Hub build environment variables either: the app does not need any to build.

## Step 1. Docker Hub account and repository

1. Sign in at https://hub.docker.com with the `adrkrz` account, which must be on Pro, Team or Business.
2. If it does not exist yet, create the repository: **My Hub > Repositories > Create repository**, name `gxpaudittrailreview`, visibility **Public**.
3. Paste the content of `docker/DockerHub-README.md` into the repository's **Overview**. Docker Hub does not read that file from Git, so update the Overview by hand whenever the file changes.

## Step 2. Put the code where Docker Hub can read it (GitHub mirror)

Docker Hub cannot connect to Azure DevOps, so the code has to be mirrored to GitHub (Bitbucket works the same way).

1. On GitHub create an empty repository, for example `<github-account>/GxPAuditTrail`. A **private** repository is fine: Docker Hub reads it through the linked account. The code is not made public, only the images are.
2. Push the Azure DevOps repository to it, from a local clone:

   ```powershell
   git remote add github https://github.com/<github-account>/GxPAuditTrail.git
   ```

   ```powershell
   git push github master --tags
   ```

3. Keep the mirror current. Docker Hub builds only when the mirror receives a push, so every release must be pushed there as well: run `git push github master --tags` after each release. To automate this, add a step to an Azure Pipeline that pushes to GitHub with a GitHub personal access token kept in a secret pipeline variable.

Only `master` and the release tags have to be mirrored.

## Step 3. Link GitHub to Docker Hub

1. In Docker Hub open **Account settings > Linked accounts** (Docker Hub also offers this link when you first open the Builds tab).
2. Select **Connect** next to GitHub and authorize Docker Hub. For a repository owned by a GitHub organization, the organization must also grant Docker Hub access (GitHub: organization Settings > Third-party access).

## Step 4. Configure the automated build

1. Open **My Hub > Repositories > gxpaudittrailreview > Builds**.
2. Select **GitHub**, then the organization/user and the mirror repository `GxPAuditTrail`.
3. Leave **Autotest** off. The repository has no `docker-compose.test.yml`, and the tests run in the Azure DevOps CI pipeline anyway.
4. Delete the default build rule (branch `master`, tag `latest`). One `latest` tag cannot serve four components.
5. Add the build rules below with the **+** icon. Each component needs two rules: one for release tags and one for `latest`.

**Release rules (Git tag `v1.0` produces `webapp-1.0` and the other three):**

| Source type | Source | Docker tag | Dockerfile location | Build context | Autobuild | Build caching |
|---|---|---|---|---|---|---|
| Tag | `/^v([0-9.]+(-[0-9A-Za-z.]+)?)$/` | `webapp-{\1}` | `AuditTrailReview.WebApp/Dockerfile` | `/` | On | On |
| Tag | `/^v([0-9.]+(-[0-9A-Za-z.]+)?)$/` | `api-{\1}` | `AuditTrailReview.IntegrationHub.API/Dockerfile` | `/` | On | On |
| Tag | `/^v([0-9.]+(-[0-9A-Za-z.]+)?)$/` | `mcp-{\1}` | `AuditTrailReview.McpServer/Dockerfile` | `/` | On | On |
| Tag | `/^v([0-9.]+(-[0-9A-Za-z.]+)?)$/` | `worker-{\1}` | `AuditTrailReview.IntegrationHub.WorkerService/Dockerfile` | `/` | On | On |

**`latest` rules:**

| Source type | Source | Docker tag | Dockerfile location | Build context | Autobuild | Build caching |
|---|---|---|---|---|---|---|
| Tag | `/^v[0-9.]+$/` | `webapp-latest` | `AuditTrailReview.WebApp/Dockerfile` | `/` | On | On |
| Tag | `/^v[0-9.]+$/` | `api-latest` | `AuditTrailReview.IntegrationHub.API/Dockerfile` | `/` | On | On |
| Tag | `/^v[0-9.]+$/` | `mcp-latest` | `AuditTrailReview.McpServer/Dockerfile` | `/` | On | On |
| Tag | `/^v[0-9.]+$/` | `worker-latest` | `AuditTrailReview.IntegrationHub.WorkerService/Dockerfile` | `/` | On | On |

Notes on the rules:
- `latest` follows **released versions only** (`v1.0`, `v1.0.1`) and never a pre-release such as `v1.1-rc1`, because the second table's regex has no suffix part. Users who do not pin a version therefore never get an unfinished build.
- `{\1}` is the first regex capture group: the version without the leading `v`.
- To also get images from every push to `master` (for testing), add rules with Source type **Branch**, Source `master` and Docker tags such as `webapp-dev`. Do not tag those `latest`.

6. Select **Save**. Docker Hub adds a webhook to the GitHub repository, and from then on every matching push starts a build.

## Step 5. Release a version

1. In Azure DevOps, make sure the CI pipeline is green on the commit you are releasing.
2. Tag the commit and push the tag to both remotes:

   ```powershell
   git tag v1.0
   ```

   ```powershell
   git push origin v1.0
   ```

   ```powershell
   git push github master v1.0
   ```

3. The push to GitHub starts eight builds (four components, versioned and `latest`). Follow them on the **Builds** tab. Each line has a build log, and the first build takes several minutes because nothing is cached yet. Builds above the plan's concurrency limit (5 on Pro, 15 on Team/Business) wait in a queue.
4. Do not move or re-push an existing release tag. Users who pinned `ATR_VERSION=1.0` expect `1.0` never to change. Release `v1.0.1` instead.

## Step 6. Verify the release

1. **Tags** tab: the new `<component>-1.0` tags and updated `<component>-latest` tags are listed.
2. Test the images exactly as a user would, in an empty folder outside the repository. Copy `docker/docker-compose.desktop-postgres.yml` there, create a `.env` with `ATR_VERSION=1.0` (see [Run docker compose locally](Run%20docker%20compose%20locally.md)), then:

   ```powershell
   docker compose -f docker-compose.desktop-postgres.yml pull
   ```

   ```powershell
   docker compose -f docker-compose.desktop-postgres.yml up -d
   ```

   Open `https://localhost:8443` and sign in with the seed account. Upload a small audit trail, and check that an API upload is picked up by the `worker` container. Afterwards remove the test stack with `docker compose -f docker-compose.desktop-postgres.yml down -v`.

Automated Builds produce `linux/amd64` images only. Users on Apple-silicon Macs then run them under emulation. If they need native `arm64` images, publish with the script and `-MultiArch` (see below).

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| No **Builds** tab, or it asks you to upgrade | The account is on the free plan. Automated Builds needs Pro, Team or Business |
| The mirror repository is not in the list | GitHub not linked, or the GitHub organization has not granted Docker Hub access (step 3) |
| Pushing to Azure DevOps starts no build | Docker Hub only watches the GitHub mirror. Push to `github` as well |
| A push to GitHub starts no build | The pushed branch/tag matches no rule (for example, the tag `1.0` was used instead of `v1.0`), or the Docker Hub webhook was removed from the GitHub repository (re-save the build settings) |
| `COPY failed: ... AuditTrailReview.Engine/...` | Build context is not `/`. Set it to `/` and give the Dockerfile location relative to the root |
| Build fails at `dotnet restore` with a network error | A temporary NuGet outage. Retry the build from the Builds tab |
| A build waits for a long time | The concurrency limit was reached; the build is queued, not stuck |

## Alternative: build from code in Azure Pipelines (recommended)

This also builds the images from the source code, on a Microsoft-hosted agent instead of Docker Hub. It needs no GitHub mirror and no paid Docker plan, and it is not affected by the 2027 retirement. This is the migration path Docker recommends. The repository already does the same for Azure Container Registry in `pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml` (`docker build -f <Dockerfile> ... .` from the repository root).

One-time setup:
1. Docker Hub: **Account settings > Personal access tokens > Generate new token**, scope **Read & Write**.
2. Azure DevOps: **Project settings > Service connections > New service connection > Docker Registry**, registry type **Docker Hub**, Docker ID `adrkrz`, the token as password, name it for example `dockerhub-adrkrz`.

A pipeline (for example `pipelines/pipeline-publish-docker-hub.yml`, run manually with the version as a parameter) then looks like this:

```yaml
trigger: none

parameters:
- name: version
  displayName: Version (for example 1.0)
  type: string

pool:
  vmImage: ubuntu-latest

strategy:
  matrix:
    webapp: { component: webapp, dockerfile: AuditTrailReview.WebApp/Dockerfile }
    api:    { component: api,    dockerfile: AuditTrailReview.IntegrationHub.API/Dockerfile }
    mcp:    { component: mcp,    dockerfile: AuditTrailReview.McpServer/Dockerfile }
    worker: { component: worker, dockerfile: AuditTrailReview.IntegrationHub.WorkerService/Dockerfile }

steps:
- task: Docker@2
  displayName: Log in to Docker Hub
  inputs:
    command: login
    containerRegistry: dockerhub-adrkrz

- script: |
    set -e
    repo=adrkrz/gxpaudittrailreview
    docker build -f "$(dockerfile)" -t "$repo:$(component)-${{ parameters.version }}" -t "$repo:$(component)-latest" .
    docker push "$repo:$(component)-${{ parameters.version }}"
    docker push "$repo:$(component)-latest"
  displayName: Build and push $(component)
```

Register it like the other pipelines (see [Azure Pipelines](Azure%20Pipelines.md)). For `arm64` images as well, replace the build/push lines with `docker buildx build --platform linux/amd64,linux/arm64 ... --push .`.

## Alternative: build on your own machine

`docker/publish-images.ps1` builds the same four images locally and pushes them:

```powershell
docker login -u adrkrz
```

```powershell
./docker/publish-images.ps1 -Version 1.0
```

Options: `-NoPush` builds only, `-MultiArch` builds `linux/amd64` + `linux/arm64` with buildx, and `-Repository <ns/name>` pushes to another repository. Use a Docker Hub access token (Read & Write) as the password for `docker login`.
