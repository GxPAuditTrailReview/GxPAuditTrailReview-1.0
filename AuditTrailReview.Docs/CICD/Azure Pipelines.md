# Azure Pipelines

Status: 2026-12-01 (last updated, version 1.0)

This page describes the five Azure DevOps pipeline definitions stored in the `pipelines/` folder and listed under *Solution Items* in `GxPAuditTrailReview.slnx`: what each one does, when it runs, and how they relate. For the Docker Compose files in the same folder, see `Run docker compose locally.md` and `Run docker compose on VPS.md`. To choose between Azure, Docker and the manual install, see [Deployment Options](../Tech/Deployment%20Options.md).

| File | Purpose | Trigger | Output |
|---|---|---|---|
| `pipelines/pipeline-ci-build-unit-test-dev-ops.yml` | Continuous integration: build the solution and run the unit tests | Automatic, on every push to `master` | Build result and published test results |
| `pipelines/pipeline-ui-tests-external-env.yml` | UI tests: run the Playwright suite against an already running environment | Manual only (`trigger: none`, `pr: none`) | Published Playwright test results |
| `pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml` | Deployment: create or update a full customer environment in Azure | Manual only (`trigger: none`) | Running Container Apps, with the initial admin password in Key Vault |
| `pipelines/pipeline-deploy-on-mikrus-vps.yml` | Deployment: create or update one Docker Compose (PostgreSQL) environment on a Mikrus VPS over SSH | Manual only (`trigger: none`, `pr: none`) | Running containers on the VPS, with the generated secrets in `/var/AuditTrailReview/.env` |
| `pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml` | Deployment: create or update a full customer environment on Azure Kubernetes Service (AKS) | Manual only (`trigger: none`) | Running Helm release `atr` in namespace `atr`, with the initial admin password in Key Vault |

The five are deliberately separate. CI stays fast and needs no Azure access or running environment. The UI tests need a reachable environment and a login, so they are run on demand against whichever environment you name. The deployments are run on demand: the Azure ones (Container Apps or AKS) need an Azure service connection, the Mikrus one only SSH access to the VPS.

**Pipelines already registered in Azure DevOps** keep the old YAML path after a file is moved into `pipelines/` or renamed. Edit each one (Pipelines > the pipeline > Edit > ⋮ > Settings, or the pipeline's YAML file path setting) and point it at `/pipelines/pipeline-ci-build-unit-test-dev-ops.yml`, `/pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml`, `/pipelines/pipeline-deploy-on-mikrus-vps.yml` or `/pipelines/pipeline-ui-tests-external-env.yml`; otherwise the push trigger and manual runs fail with "file not found".

## 1. `pipelines/pipeline-ci-build-unit-test-dev-ops.yml` (CI build and unit tests)

**Trigger:** every commit to `master`. **Agent:** Microsoft-hosted `windows-latest`.

Steps, in order:

1. **Use .NET 10 SDK** (`UseDotNet@2`, `10.0.x`).
2. **Debug: list projects.** Prints the working directory and every `.csproj`, to help diagnose path problems.
3. **Restore** (`dotnet restore`).
4. **Build** (`dotnet build --configuration Release --no-restore`) for the whole solution.
5. **Run unit tests.** Runs only `AuditTrailReview.UnitTest` (MSTest, EF Core InMemory/Sqlite, so no SQL Server is needed) and writes `.trx` files to the agent's temp folder.
6. **Publish test results** (`PublishTestResults@2`, `condition: always()`), so results show in the Tests tab even when a test fails.

**Intentionally not run:** the Selenium UI tests (`AuditTrailReview.UISeleniumTest`). The step is present but commented out. The suite's own fixture starts the WebApp and its default config needs no pipeline variables. The blocker is that CI has no step to provision the LocalDB database, because the schema is raw SQL scripts and there are no EF migrations (see `AuditTrailReview.Database/Database schema/`). The Playwright suite is not run in the build pipeline either; it has its own manual pipeline, see section 2 below.

CI does not produce deployable artifacts, publish images, or touch a database.

## 2. `pipelines/pipeline-ui-tests-external-env.yml` (Playwright UI tests)

**Trigger:** none (`pr: none` too); queue it manually. **Agent:** Microsoft-hosted `windows-latest` by default, or a self-hosted pool you name. Job timeout: 60 minutes.

Runs the Playwright UI tests (`AuditTrailReview.UIPlaywrightTest`) against an already running environment. The tests do not start a WebApp themselves; they drive a browser (headless Edge) against `baseUrl`.

Register it: Pipelines > New pipeline > Azure Repos Git > Existing Azure Pipelines YAML file > `/pipelines/pipeline-ui-tests-external-env.yml`. Then **Run pipeline** and type in:

| Parameter | Meaning |
|---|---|
| `baseUrl` | Full URL of the environment, e.g. `https://atr-test.example.com` |
| `loginEmail` / `loginPassword` | An existing account in that environment (the seeded admin exists only if the user table was empty at first start) |
| `testFilter` | Optional `dotnet test --filter` expression; blank = all tests |
| `agentPool` / `selfHostedPoolName` | Use a self-hosted pool when the environment is not reachable from the internet |

**Permission:** typing free-text parameters requires the **Edit queue build configuration** permission on this pipeline (Pipelines > the pipeline > ⋮ > Manage security). Without it the Run dialog refuses with "To change variables and free-text parameters, you need the 'Edit queue build configuration' permission". The only alternative is a fixed dropdown of environments with the URL/login stored in variable groups.

The parameters become `ATR_PLAYWRIGHT_BASE_URL`, `ATR_PLAYWRIGHT_EMAIL` and `ATR_PLAYWRIGHT_PASSWORD` (see `TestConfig.cs`). The pipeline fails fast on a missing URL/login or an unreachable site, then publishes the TRX results to the run's Tests tab.

Steps, in order: use .NET 10 SDK; validate the parameters (URL must be http(s), login and password required, password registered as a secret so it is masked); check the environment is reachable (up to 12 attempts, 10 s apart; a redirect or 401/403 counts as up, only network errors and 5xx retry); restore and build the UI test project in Release; run the tests with the optional filter; publish the TRX results (`condition: always()`, fails the run on failed tests).

Limits: the tests upload a small CSV and create a scan, so do not target production. Runtime parameters are not secret: the password is masked in logs but visible in the run's Parameters view. The environment must be reachable from the agent; for a private environment use a self-hosted pool.

## 3. `pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml` (Azure deployment)

**Trigger:** none; queue it manually from Azure DevOps. **Agent:** Microsoft-hosted `ubuntu-latest` by default, or a self-hosted pool you name.

Starting from only a resource group name, it creates the resource group and all Azure resources (Bicep templates in `deploy/infra`), builds and pushes the four container images, applies the SQL schema, and creates or updates the Container Apps. Running it again with the same resource group is an update; a different resource group is a second, independent environment. The full walkthrough is in `deploy/README.md`.

### Parameters

| Parameter | Default | Meaning |
|---|---|---|
| `resourceGroup` | `rg-gxpaudittrail` | Resource group to create or reuse. All resource names derive from its id, so they are stable across runs |
| `location` | `polandcentral` | Region for **all** resources (passed to both Bicep templates; it is not taken from the resource group). Pick a region your subscription may create resources in; see "Things to keep in mind" |
| `azureSubscription` | `atr-azure` | Azure Resource Manager service connection |
| `adminEmail` | (required) | E-mail of the initial WebApp admin; the password is generated into Key Vault |
| `imageTag` | `auto` | Image tag; `auto` (or empty) uses the build id, which is new on every run |
| `agentPool` | `Azure Pipelines` | Keep for Microsoft-hosted `ubuntu-latest`, or type a self-hosted pool name |
| `openSqlFirewall` | `true` | Temporarily open the SQL firewall for the agent IP while the schema is applied |
| `deployMcp` | `true` | Also build and deploy the MCP server |
| `runSmokeTests` | `true` | Run HTTP checks after the rollout |

### Stages

The order matters: each stage depends on the previous one.

1. **Provision** (Azure resources). Creates the resource group if missing, works out who is running (user or service principal, from the access token, so no Microsoft Graph permission is needed), and deploys `deploy/infra/foundation.bicep` (container registry, Key Vault, Azure SQL, managed identity, Container Apps environment). It then assigns four roles **by name** with `az role assignment create` (the CLI resolves the built-in role ids; a hard-coded `AcrPush` id in Bicep was rejected by ARM): `AcrPush` and `Key Vault Secrets Officer` for the pipeline identity, `AcrPull` and `Key Vault Secrets User` for the apps' managed identity. Finally it seeds two secrets into Key Vault once and keeps them on later runs: `atr-encryption-key` (shared by all apps) and `atr-admin-password`. Neither is printed.
2. **Build** (images). A matrix job builds and pushes `atr-webapp`, `atr-api`, `atr-worker` and, if enabled, `atr-mcp` to the registry created in stage 1, each from its own Dockerfile and tagged with the chosen tag.
3. **Database** (SQL schema). Runs `deploy/Deploy-Database.ps1`: applies the snapshot if the database is empty, then the incremental SQL scripts, and creates the database user for the apps' managed identity (`CREATE USER ... WITH SID`, so no Microsoft Graph permission is needed). The snapshot is an SSMS whole-database export, so only the part between its first `USE [GxPAuditTrail]` and its last `USE [master]` is run; its `CREATE DATABASE ... FILENAME = ...` preamble is not valid on Azure SQL. The schema is applied before the new code runs.
4. **Rollout** (Container Apps). Deploys `deploy/infra/apps.bicep` with the new image tag. Apps are ordered Worker, API, WebApp, MCP, so the worker runs the new code before the API accepts new-format jobs; the worker is pinned to one replica. Then, if `runSmokeTests` is on, it checks that the WebApp URL returns 200 and, for MCP, that `/health` returns 200 and `/mcp` without a key returns 401. Each request times out after 30 seconds, and when any check fails the step prints the recent console logs of every Container App in the resource group, so the cause is in the pipeline log.

### Security model

- The apps reach Azure SQL with a managed identity (Entra-only auth), so no SQL password exists.
- Secrets live in Key Vault and are generated by the pipeline.
- Provision, Database and Rollout run as deployment jobs against the Azure DevOps Environment `atr-<resourceGroup>`, so one approval check on that environment gates every stage that changes Azure.

### One-time setup per Azure DevOps project

- An Azure Resource Manager service connection (default name `atr-azure`) whose identity has Owner, or Contributor plus User Access Administrator, on the subscription or on an existing empty resource group. It creates role assignments (registry push, Key Vault, managed identity), which Contributor alone cannot do.
- An Environment named `atr-<resourceGroup>` (Pipelines > Environments, resource type None), created before the first run. It is not reliably auto-created, and the run fails with "Environment ... could not be found" without it. An approval check is optional.

### Things to keep in mind

- The schema is applied before the new apps roll out. For a release that drops columns, the previous revisions can still be running briefly against the new schema.
- A Worker Service must run wherever the API does, otherwise API upload jobs stay `Queued`; this pipeline always deploys the worker.
- No pipeline step runs the tests. Run `pipelines/pipeline-ci-build-unit-test-dev-ops.yml` (or `dotnet test` locally) before deploying.
- **Region restrictions.** A subscription can be barred from creating resources in a region ("The selected region is currently not accepting new customers", `RequestDisallowedByAzure`). `westeurope` was refused for the first test subscription; `polandcentral` worked. If Provision fails like this, run again with another `location`.
- **Reading the initial admin password.** Subscription Owner is not enough: the vault uses Azure RBAC for secrets, so give yourself **Key Vault Secrets User** on the vault (Access control (IAM)), then open the secret `atr-admin-password`. Change the password after the first login.
- **SQL client package.** The WebApp, API and Worker use `Microsoft.Data.SqlClient` 7.x, whose Entra ID (managed identity) login lives in the separate package `Microsoft.Data.SqlClient.Extensions.Azure`. Both are referenced explicitly at the same version in those three projects. Without it the apps crash at startup with "Cannot find an authentication provider for 'ActiveDirectoryManagedIdentity'". Keep the two versions in step when upgrading.
- **Replica limits.** The WebApp is pinned to one replica because ASP.NET Data Protection keys are not shared between instances (several replicas would break login cookies). The Worker is pinned to one replica by design.
- **Forwarded headers.** The WebApp trusts `X-Forwarded-*` only from the private networks set in `ForwardedHeaders__KnownNetworks` (apps.bicep). After the first deployment, check the user login log shows real client IPs.

## 4. `pipelines/pipeline-deploy-on-mikrus-vps.yml` (Mikrus VPS deployment)

**Trigger:** none (`pr: none` too); queue it manually. **Agent:** Microsoft-hosted `ubuntu-latest` by default, or a self-hosted pool you name. Job timeout: 60 minutes.

Starting from nothing but SSH access to a Mikrus VPS, it packages this checkout, uploads it, installs Docker if missing, generates the secrets once and starts `docker/docker-compose.postgres.yml` (PostgreSQL, WebApp, API, Worker, MCP and the backup container). The images are built **on the VPS**, not on the agent, and nothing is pushed to a registry. The remote half of the logic is `deploy/mikrus/remote-deploy.sh`, piped to the VPS over SSH. For the compose stack itself and the manual equivalent, see `Run docker compose on VPS.md`.

There is one environment per VPS: fixed folder `/var/AuditTrailReview`, ports 8080 (WebApp), 8081 (API) and 8082 (MCP). Running it again redeploys the code and keeps the data and the generated `.env`.

### Parameters

| Parameter | Default | Meaning |
|---|---|---|
| `sshHost` | (required) | VPS host name or IP only, e.g. `srvXX.mikr.us` (no `ssh`, `user@` or port) |
| `sshPort` | `22` | SSH port (Mikrus usually gives a non-standard one) |
| `sshUser` | `root` | SSH user |
| `adminEmail` | (required) | E-mail of the initial WebApp admin; the password is generated on the VPS |
| `resetDatabase` | `false` | **Destroys all data**: `docker compose down -v` removes the database volume before starting |
| `agentPool` | `Azure Pipelines` | Keep for Microsoft-hosted `ubuntu-latest`, or type a self-hosted pool name |

### Steps

1. **Validate parameters, install sshpass.** Fails fast if the secret variable `VPS_SSH_PASSWORD` is missing, trims stray whitespace from pasted values, checks the port is numeric, the host and user contain only allowed characters and the e-mail looks valid, and names the bad value in the error. Registers the password as a secret so it is masked, and renames the run to `Mikrus deploy - <host> - <build id>`.
2. **Package the code.** Tars the checkout into the agent's temp folder, excluding `.git`, `bin`, `obj`, `backups` and `.env`.
3. **Upload and deploy.** Copies the tarball to `/tmp` on the VPS with `scp`, then runs `remote-deploy.sh` there over `ssh`. The password travels in the `SSHPASS` environment variable (`sshpass -e`), never on a command line. Host keys are accepted on first use (`StrictHostKeyChecking=accept-new`); only password authentication is used. At the end it prints the WebApp and MCP URLs and the command to read the admin password.

On the VPS, `remote-deploy.sh`:

- installs Docker from `get.docker.com` if it is not there;
- unpacks the code into `/var/AuditTrailReview`;
- on the **first run only**, writes `.env` (`chmod 600`) with a generated `ENCRYPTION_KEY`, `POSTGRES_PASSWORD` and `SEED_ADMIN_PASSWORD`, the `SEED_ADMIN_EMAIL`, `POSTGRES_BIND=127.0.0.1` (Postgres is not exposed outside the VPS) and `TRUSTED_PROXY_NETWORK=172.16.0.0/12`. None of the secrets is printed in the pipeline log;
- refuses to continue if there is no `.env` but an old `gxpaudittrail_postgres_data` volume exists, because Postgres only reads its password when it first initializes the volume and the old data is encrypted with the old key. Re-run with `resetDatabase` ticked (deletes the data) or restore the old `.env`;
- if `resetDatabase` is on, removes the containers and the database volume;
- runs `docker compose build` and `up -d`, then waits (up to 36 attempts, 5 s apart) for the WebApp on 8080 (200 or 3xx), the API on 8081 (any 2xx-4xx) and MCP `/health` on 8082 (200). If one does not come up it prints `docker compose ps` and the last 80 log lines and fails the run.

### One-time setup per Azure DevOps project

- Register it: Pipelines > New pipeline > Azure Repos Git > Existing Azure Pipelines YAML file > `/pipelines/pipeline-deploy-on-mikrus-vps.yml`.
- Add a **secret** pipeline variable `VPS_SSH_PASSWORD` (Edit > Variables > New variable, tick "Keep this value secret"). It is deliberately not a runtime parameter: parameters are visible in the run details, secret variables are not.
- In the Mikrus panel, map a subdomain to port 8080 (WebApp, for HTTPS) and, if used, one to 8082 (MCP).

### Things to keep in mind

- **Reading the initial admin password:** `ssh -p <port> <user>@<host> grep SEED_ADMIN_PASSWORD /var/AuditTrailReview/.env`. Change it after the first login. The seeded admin is only created if the user table is empty.
- **Keep `.env`.** It holds the Postgres password and the encryption key fixed at first start; losing it makes the existing data unreadable. It is excluded from the uploaded package, so a redeploy never overwrites it.
- The VPS runs **PostgreSQL**, not SQL Server, so provider-specific code paths (for example `ScanUploadJobProcessor`'s PostgreSQL branch) are exercised here and not by the unit tests or a local SQL Server run.
- Building the images on the VPS uses its CPU and memory; on a small Mikrus plan the build is the slowest part of the run.
- No pipeline step runs the tests. Run `pipelines/pipeline-ci-build-unit-test-dev-ops.yml` first, and afterwards the UI tests against the WebApp's Mikrus subdomain.

## 5. `pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml` (AKS deployment)

The Kubernetes alternative to section 3, for customers that require Kubernetes, private networking or several environments on one cluster. For a single environment, section 3 (Container Apps) is less to operate. It uses the same foundation (`deploy/infra/foundation.bicep`), the same images and the same database step; the differences are:

| Stage | What it does |
|---|---|
| Provision | As in section 3, plus `deploy/infra/aks.bicep`: AKS (Kubernetes 1.36, Azure Linux 3 nodes) with Entra ID + Azure RBAC (no local admin account), OIDC issuer and workload identity, a federated credential on the apps' managed identity for service account `atr/atr-app`, Key Vault CSI driver, Gateway API (GatewayClass `approuting-istio`) with a static public IP, Container Insights (with its data collection rule, to the foundation's Log Analytics workspace), weekly maintenance window for automatic patch and node-image upgrades. Grants the kubelet identity `AcrPull`, the cluster identity *Network Contributor* on the resource group (to attach the public IP) and the pipeline identity *Azure Kubernetes Service RBAC Cluster Admin* |
| Build | Same as section 3 |
| Database | Same as section 3 (the contained DB user is the same managed identity) |
| Rollout | Waits for the GatewayClass, installs cert-manager with Gateway API support, then the Helm chart `deploy/helm/atr` in two steps: the worker on the new tag first, then all apps; checks that the Gateway got the static IP; prints the IP and URLs; smoke tests as in section 3, plus the HTTP to HTTPS redirect |

Parameters on top of section 3's: `baseDomain` (WebApp on `<baseDomain>`, API on `api.<baseDomain>`, MCP on `mcp.<baseDomain>`; `auto`, the default, = `<gateway-ip>.nip.io`, test only), `aksSkuTier` (`Standard` with SLA or `Free`), `nodeCount`, `certManagerVersion`. The resource group defaults to `rg-gxpaudittrail-aks`, so it does not touch the Container Apps environment. One-time setup is the same as section 3 (service connection and the `atr-<resourceGroup>` Environment), with two additions:

- Create the Environment with resource type **None**, not Kubernetes. The cluster does not exist yet, and the pipeline reaches it through the service connection, so it does not need that link.
- Check the **vCPU quota** in the chosen region. The two default `Standard_D4ds_v5` nodes need 8 vCPUs, and node upgrades temporarily need 4 more, so you need **12 available** in both the *Ddsv5* family quota and *Total Regional vCPUs*. Without them, Provision stops at the cluster with `ErrCode_InsufficientVCPUQuota`, after the foundation (including the SQL database) already exists and is costing money. Request more quota, then use *Rerun failed jobs*; the pipeline reuses what exists.

Things to keep in mind:

- **DNS:** create A records for the three hostnames pointing at the gateway IP. It is a static IP printed at the end of the Provision stage, so DNS can be set up before Rollout, and it stays the same if the Gateway is recreated. Until the names resolve, Let's Encrypt cannot issue the certificates and the smoke tests fail; cert-manager keeps retrying, or re-run the pipeline once DNS is in place.
- **Your own domain:** set `baseDomain` on **every** run. If it goes back to `auto`, the `nip.io` addresses return and your domain stops working. Start a **new run** to change it, because *Rerun failed jobs* keeps the old settings. The old addresses stop working, so update `BaseUrl` in the Console client, MCP clients and other integrations. The steps, including DNS and certificate checks, are in the article *Deploying GxPAuditTrailReview on Azure - AKS*, section "Using your own domain". Delete the DNS records before removing an environment.
- **Cost:** `aksSkuTier` `Free` only removes the charge for the control plane; the nodes, SQL database, registry and public IP still cost money. The default is `Standard`, so choose `Free` on every test run. The foundation also creates an empty Container Apps environment (`cae-atr-...`), which AKS does not use.
- **Resource groups:** besides the one you name, AKS creates a node resource group (`MC_...`) that it manages, so do not change anything in it. Azure may also create `NetworkWatcherRG` for the region. Delete only the named resource group when you remove a test environment. This also deletes the database.
- **Replicas:** the WebApp and the Worker run one replica each with the `Recreate` strategy, for the same reasons as on Container Apps (unpersisted Data Protection keys; sequential job processing). Every WebApp pod restart (deployment, node upgrade in the maintenance window) signs users out and fails Immediate-tier uploads in progress; a Worker restart requeues its current job.
- **Uploads:** the WebApp and API routes have a one-hour request timeout (`gateway.uploadTimeout`). AKS does not support configuring a body-size limit on this gateway, so the apps' own 750 MiB limit is the one that applies. Test an upload close to that size on each new environment.
- **Client IPs:** the Gateway's Service uses `externalTrafficPolicy: Local` to keep the caller's address, and the WebApp trusts `X-Forwarded-*` only from the pod range `10.244.0.0/16` (`podCidr` in `aks.bicep`). Check that the user login log shows real client IPs after the first deployment.
- **Gateway:** this replaces the managed NGINX of the application routing add-on, whose Azure support ends in November 2026; NGINX is not enabled. Use only Gateway API resources: Istio's own CRDs (`EnvoyFilter`, `VirtualService`) are not supported, and it cannot be combined with the Istio service mesh add-on. AKS runs at least two gateway pods. There is no plain-HTTP mode, because sign-in needs HTTPS.
- **Versions:** `kubernetesVersion` in `aks.bicep` pins the Kubernetes minor version (1.36); only patch versions are upgraded automatically. To move to a newer one, first set `certManagerVersion` to a release that supports both the old and the new version, then change `kubernetesVersion`. If the cluster is upgraded by hand, update `aks.bicep` too. AKS upgrades the Gateway API CRDs with each Kubernetes minor version. cert-manager is not upgraded by AKS (1.21 supports Kubernetes 1.33 to 1.36).
- **Logs:** container logs go to the `ContainerLogV2` table of the foundation's Log Analytics workspace. After the first deployment, check that they arrive (allow 10 to 15 minutes). Log Analytics charges by the amount of data collected.
- **Validation:** the cluster configuration (`aks.bicep`, the chart values) is part of the validated system; the maintenance window keeps automatic upgrades to a known slot for change control.
- **Not yet proven in your environment:** a successful run is a good start but not enough. On each new environment also check client IPs in the user login log, a large upload, Worker recovery after a restart and the container logs (see *Check these before real use* in the article above). Use test data only until you have.

## How they fit together

```text
push to master ──> pipeline-ci-build-unit-test-dev-ops.yml ──> build + unit tests   (automatic)

manual run     ──> pipeline-deploy-on-azure-cloud-container-apps.yml
                     Provision ─> Build images ─> Database ─> Rollout + smoke tests

manual run     ──> pipeline-deploy-on-azure-cloud-container-aks.yml
                     Provision (+ AKS) ─> Build images ─> Database ─> Helm rollout + smoke tests

manual run     ──> pipeline-deploy-on-mikrus-vps.yml
                     Validate ─> Package ─> Upload + remote-deploy.sh (docker compose, Postgres)

manual run     ──> pipeline-ui-tests-external-env.yml  ──> Playwright tests against the
                     (point it at the environment just deployed, or any other test URL)
```

A typical release: CI is green on `master`, run one of the deployment pipelines (Azure Container Apps, AKS or Mikrus VPS), then run the UI tests against the new environment's WebApp URL (not production).
