# Deploying a customer environment to Azure

`pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml` creates and updates a whole environment from **one resource group name**.

## One-time setup (per Azure DevOps project)

1. Create one **Azure Resource Manager** service connection (workload identity federation recommended).
   Its identity needs **Owner**, or **Contributor + User Access Administrator**, on the subscription
   (or on an existing empty resource group). It creates role assignments, which Contributor cannot.
2. Create an Environment named `atr-<resourceGroup>` (default `atr-rg-gxpaudittrail`, resource type
   None) under Pipelines -> Environments. Required: without it the run fails with "Environment
   ... could not be found". Optionally add an approval check; create one per resource group.
3. Pipelines -> New pipeline -> existing YAML -> `/pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml`.

## Each deployment

Run the pipeline and fill in `adminEmail`. `azureSubscription` defaults to `atr-azure`, so name
your service connection exactly that (or override the parameter). The
resource group defaults to `rg-gxpaudittrail`; change `resourceGroup` only to deploy a second,
separate environment. `location` (default `polandcentral`) is the region for all resources; if
Azure answers "region not accepting new customers", pick another one. `imageTag` and `deployMcp`
are optional.

| Stage | What it does |
|---|---|
| Provision | Creates the resource group if missing, then `infra/foundation.bicep`: ACR, Key Vault, Azure SQL server + database (Entra-only), managed identity, Log Analytics, Container Apps environment. Seeds `atr-encryption-key` and `atr-admin-password` in Key Vault once. |
| Build | Builds and pushes the four images to the new ACR. |
| Database | `Deploy-Database.ps1`: snapshot if empty, incremental scripts, and the contained DB user (db_owner) for the apps' managed identity. |
| Rollout | `infra/apps.bicep`: Worker, API, WebApp, (MCP) Container Apps on the new tag, then smoke tests. |

Re-running with the same resource group converges; a new `imageTag` (default: build id) is a release.

## After the first run

- WebApp URL is printed by the Rollout stage. Log in as `adminEmail`; the password is the Key Vault
  secret `atr-admin-password` (give yourself the *Key Vault Secrets User* role to read it). Change it on first login.
- Key Vault, SQL and ACR names are derived from the resource group id, so they are stable per group.
- Subscription Owner cannot read Key Vault secrets by itself: grant yourself **Key Vault Secrets User** on the vault first.
- If a Container App crash-loops, the pipeline's smoke-test step prints every app's recent logs. The WebApp, API and Worker need both `Microsoft.Data.SqlClient` and `Microsoft.Data.SqlClient.Extensions.Azure` (same version) for managed-identity SQL login.

## Custom domain (optional)

Set the pipeline parameter `customDomain` (e.g. `demo.example.com`) to serve the WebApp on your own hostname with a free managed certificate. Before the run, create two DNS records at your DNS provider: a `CNAME` for the hostname pointing to the WebApp FQDN, and a `TXT` record `asuid.<hostname>` holding the app's `customDomainVerificationId` (`az containerapp show -n <web app> -g <rg> --query properties.customDomainVerificationId -o tsv`). Do not have a separate DNS zone for the subdomain. The first run binds the hostname and requests the certificate; later runs find the certificate and keep the binding. Leave the parameter empty to use only the `azurecontainerapps.io` address, but note that a domain bound by hand in the portal is removed by the next deployment if the parameter is empty.

Full details, parameters and troubleshooting: `AuditTrailReview.Docs/CICD/Azure Pipelines.md` and `AuditTrailReview.Docs/Tech/Technical Manual.md` section 7.

## Alternative: Azure Kubernetes Service (AKS)

`pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml` deploys the same environment to AKS instead of Container Apps. Use it when a customer requires Kubernetes or private networking, or when you host several environments on one cluster. For a single environment, Container Apps is less to operate. Setup is the same (service connection, `atr-<resourceGroup>` Environment); register the pipeline from `/pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml`.

| Stage | What it does |
|---|---|
| Provision | `infra/foundation.bicep` as above, plus `infra/aks.bicep`: the cluster (Kubernetes 1.36 on Azure Linux 3, Entra ID + Azure RBAC, workload identity, Key Vault CSI driver, Gateway API with a static public IP, Container Insights with its data collection rule, weekly maintenance window) and a federated credential so pods in `atr/atr-app` sign in as the apps' managed identity. Grants AcrPull to the nodes, Network Contributor on the resource group to the cluster identity (to attach the public IP) and AKS RBAC Cluster Admin to the pipeline identity. Prints the gateway IP. |
| Build, Database | Same as above. |
| Rollout | cert-manager with Gateway API support (Let's Encrypt), then `helm upgrade --install atr helm/atr`: worker on the new tag first, then all apps. Checks that the Gateway got the static IP, prints the URLs, then smoke tests. |

- **Hostnames:** set `baseDomain` (e.g. `atr.example.com`) to get the WebApp on `atr.example.com`, the API on `api.atr.example.com` and MCP on `mcp.atr.example.com`. Create A records for all three pointing at the gateway IP printed by Provision (it is static, so this can be done before Rollout); certificates are issued once DNS resolves. If `baseDomain` is `auto` (the default), the hosts are `<ip>.nip.io`, which is for testing only.
- **Chart values:** see `helm/atr/values.yaml`. The pipeline fills in the Azure names; resources, replicas and the 1-hour upload timeout are defaults there. The upload size limit (750 MiB) is enforced by the apps, not by the gateway.
- **Gateway:** AKS's application routing Gateway API implementation (`approuting-istio`), the replacement for its managed NGINX, whose support ends in November 2026. Use only Gateway API resources, not Istio's own CRDs.
- **Kubernetes version:** pinned by `kubernetesVersion` in `infra/aks.bicep`; keep it within the range `certManagerVersion` supports (see `Azure Pipelines.md` section 5).
- **Access the cluster:** `az aks get-credentials -g <rg> -n <cluster>` then `kubelogin convert-kubeconfig -l azurecli`. You need an AKS RBAC role on the cluster (for example *Azure Kubernetes Service RBAC Reader* to look, *Cluster Admin* to change).
- The same single-replica rules apply (below). Pods restart more often on Kubernetes (deployments, node upgrades in the maintenance window), and each WebApp restart signs users out.

## Things to know

- **WebApp is pinned to one replica**: Data Protection keys are not persisted/shared, so more replicas would break login cookies.
- **Worker is pinned to one replica** by design (sequential job processing).
- SQL uses a public endpoint with "Allow Azure services" and Entra-only auth. For private networking, add a VNet and private endpoint to `foundation.bicep` and use a self-hosted pool.
- `ForwardedHeaders__KnownNetworks` is set to the private ranges Container Apps ingress comes from. Verify the user login log shows real client IPs after the first deployment.
- The Worker's FTP settings are configured in the app (AdminPanel/Settings), not here. The SMTP password and AI keys are also set in the app.
