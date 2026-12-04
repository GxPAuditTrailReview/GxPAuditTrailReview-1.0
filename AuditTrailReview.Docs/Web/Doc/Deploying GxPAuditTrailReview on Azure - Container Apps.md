# From a resource group name to a running audit trail review platform: deploying GxPAuditTrailReview on Azure - Container Apps

Getting a GxP tool onto a server is usually a week of tickets: a VM, a database, a certificate, a service account, a firewall rule, and someone who remembers which script to run first. We wanted the opposite for GxPAuditTrailReview on Azure. You give one pipeline an **e-mail address and a resource group name**, and you get a complete, running environment: web app, API, background worker, database and secrets, with no password typed anywhere.

This article walks through how that works, what gets created, and the few things that will trip you up the first time.

## What you are deploying

GxPAuditTrailReview is four components sharing **one SQL Server database**:

| Component | Role |
|---|---|
| **WebApp** | Razor Pages UI and ASP.NET Core Identity. Where reviewers work. |
| **Integration Hub API** | API-key HTTP API for scripted uploads. |
| **Worker Service** | Background host that processes queued upload jobs and polls FTP. |
| **MCP server** (optional) | Read-only data exploration for QA, protected by a key. |

One detail shapes the whole design: the API never processes a file itself. Every API upload is stored as a queued job and answered with `202` plus a job id, and the Worker picks it up. So **a Worker must run wherever the API runs**, or uploads sit in `Queued` forever. The Azure pipeline always deploys one.

On Azure each component becomes an **Azure Container App**, the database becomes **Azure SQL**, and everything else (registry, secrets, logging) is plain supporting infrastructure.

If a customer requires Kubernetes, the same foundation can host the applications on Azure Kubernetes Service instead. See *Deploying GxPAuditTrailReview on Azure - AKS*.

## The Azure layout

Everything lives in one resource group:

- **Azure Container Registry**: holds the four images.
- **Azure Key Vault**: holds the shared encryption key and the initial admin password.
- **Azure SQL server and database** (`GxPAuditTrail`, Standard S1 by default, raise it for production).
- **User-assigned managed identity**: used by all four apps.
- **Log Analytics workspace and Container Apps environment**: where the apps run and log.

After a full run, with the optional MCP server included, the resource group looks like this in the Azure portal:

![Azure portal: the rg-gxpaudittrail resource group with the container registry, four Container Apps, Container Apps environment, SQL server and database, managed identity, key vault and Log Analytics workspace](images/azure-container-apps-resource-group.png)

Two security choices are worth calling out, because they remove whole classes of problems:

1. **No SQL password exists.** The SQL server is Entra-only. The apps connect with `Authentication=Active Directory Managed Identity`, and only that identity has a database user.
2. **No secret passes through the pipeline logs or the Bicep templates.** The apps reference Key Vault secrets through the managed identity. The one value every app must share, `Security__EncryptionKey`, is generated once into Key Vault and never printed.

## Before the first run: one-time setup

This is done once per Azure DevOps project and takes about ten minutes.

1. **Create an Azure Resource Manager service connection** named `atr-azure` (workload identity federation is recommended). Its identity needs **Owner**, or **Contributor plus User Access Administrator**, on the subscription or on an existing empty resource group. Contributor alone is not enough: the pipeline creates role assignments.
2. **Create an Environment** named `atr-<resourceGroup>`, for example `atr-rg-gxpaudittrail`, with resource type *None*. This step is not optional. Without it the run fails with "Environment ... could not be found". It is also the natural place to add an **approval check**, which then gates every stage that changes Azure.
3. **Register the pipeline** from the existing YAML file `/pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml`.

## Running it

Queue the pipeline and fill in `adminEmail`. That is the only required parameter. The useful optional ones:

| Parameter | Default | When to change it |
|---|---|---|
| `resourceGroup` | `rg-gxpaudittrail` | To create a second, fully independent environment (for example a test one) |
| `location` | `polandcentral` | If Azure refuses the region (see the pitfalls below) |
| `imageTag` | `auto` (build id) | To redeploy or roll back to a known tag |
| `deployMcp` | `true` | Turn off if you do not need the MCP server |
| `runSmokeTests` | `true` | Leave on |

The pipeline then runs four stages, in this order, and the order matters.

### 1. Provision

Creates the resource group if it is missing, then deploys `foundation.bicep`. All resource names are derived from the resource group id, so the same group always yields the same names and a re-run only converges.

It then grants four roles, by name rather than by hard-coded id: the pipeline gets `AcrPush` and `Key Vault Secrets Officer`; the apps' managed identity gets `AcrPull` and `Key Vault Secrets User`. Finally it seeds `atr-encryption-key` and `atr-admin-password` into Key Vault, only if they do not already exist. Role assignments can take a few minutes to propagate, so the script retries instead of failing.

A small, practical trick here: the pipeline works out whether it runs as a user or a service principal by reading the access token claims, so you never have to grant it Microsoft Graph permissions.

### 2. Build

A matrix job builds and pushes `atr-webapp`, `atr-api`, `atr-worker` and (optionally) `atr-mcp` to the new registry, each from its own Dockerfile.

### 3. Database

This project deliberately uses **raw, numbered SQL scripts instead of EF migrations**, and the pipeline honours that. `Deploy-Database.ps1` applies the current snapshot if the database is empty, then the incremental scripts in version order, then creates the contained database user for the apps' managed identity.

The schema is applied *before* the new apps roll out, which is the right default. The trade-off to remember: for a release that **drops columns**, the previous revisions can still be running for a moment against the new schema.

### 4. Rollout

Deploys `apps.bicep` with the new image tag. The apps are created in the order **Worker, API, WebApp, MCP**, so the Worker runs the new code before the API starts accepting new-format jobs. Then the smoke tests check that the WebApp returns `200`, and that the MCP endpoint answers `200` on `/health` and `401` on `/mcp` without a key. If anything fails, the pipeline prints the recent console logs of every Container App, so you do not need the portal to find the cause.

## After the first run

The Rollout stage prints the WebApp URL. Log in with the `adminEmail` you supplied. The initial password is the Key Vault secret `atr-admin-password`.

One thing surprises almost everyone: being subscription **Owner** does not let you read that secret. The vault uses Azure RBAC, so first give yourself **Key Vault Secrets User** on the vault, then open the secret. Change the password at first login.

Some settings are intentionally **not** part of the deployment and are configured in the application afterwards, under *Admin Panel > Settings*: FTP polling (off by default), the SMTP password and the AI provider keys.

## Updating and promoting

Re-running the pipeline with the same resource group is an update. With `imageTag` left on `auto`, every run produces a new tag and therefore a new release. A sensible release routine:

1. CI is green on `master` (build plus unit tests; the deployment pipeline does not run tests).
2. Run the deployment pipeline.
3. Run the manual Playwright UI-test pipeline against the new WebApp URL. Never point it at production, because it uploads a small file and creates a scan.

## Pitfalls we hit, so you do not have to

- **"Region is not accepting new customers."** Some subscriptions are barred from some regions. `westeurope` was refused on our first test subscription, `polandcentral` worked. Re-run with another `location`.
- **Crash at startup: "Cannot find an authentication provider for ActiveDirectoryManagedIdentity".** Managed-identity SQL login needs both `Microsoft.Data.SqlClient` and `Microsoft.Data.SqlClient.Extensions.Azure`, at the same version. Keep them in step when upgrading.
- **Do not scale the WebApp beyond one replica.** ASP.NET Data Protection keys are not shared between instances, so a second replica randomly breaks login cookies. The Worker is also pinned to one replica by design, because it processes jobs strictly one at a time.
- **Check client IPs after the first deployment.** The WebApp trusts `X-Forwarded-*` only from the private ranges Container Apps ingress uses. Confirm the user login log shows real client addresses rather than internal ones.
- **Large uploads are slow, not stuck.** A big file holds up every job queued behind it. Size the Worker's CPU and memory for your biggest expected export.

## Honest limits

This setup is a solid pilot or customer environment, but it is not a finished hardened production landing zone:

- SQL uses a **public endpoint** with "Allow Azure services" and Entra-only authentication. For private networking you would add a VNet and private endpoint to `foundation.bicep` and run the pipeline on a self-hosted agent pool.
- **Computer system validation is the customer's responsibility**, under your own quality system. Our Validation Package is a set of templates you adapt and execute yourself; we run only our automated tests at release. The templates are written around the manual SQL Server install. The Azure path runs the same SQL Server schema, so it stays close to them, but its installation steps (the pipeline, Container Apps, Key Vault, managed identity) are different. Plan to adapt your IQ/OQ evidence to them and have QA approve it.
- Docker Compose on a VPS is the other production deployment, and the cheaper one, but you run the server yourself and its PostgreSQL schema has no upgrade path yet. See *Running GxPAuditTrailReview on a VPS with Docker*, and the cost comparison *Hosting GxPAuditTrailReview: cloud or your own server*.

## Takeaway

One service connection, one Environment, one pipeline, one e-mail address. From there everything is derived: names from the resource group, secrets from Key Vault, database access from a managed identity. The result is repeatable (run it again and it converges), reviewable (an approval check gates every change) and free of shared passwords, which is the kind of boring that a GxP tool should be.
