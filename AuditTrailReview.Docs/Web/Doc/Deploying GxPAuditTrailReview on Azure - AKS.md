# What is actually running? Deploying GxPAuditTrailReview on Azure - AKS

Some customers run everything on Kubernetes, or need several environments on one platform. For them, GxPAuditTrailReview can also be deployed to **Azure Kubernetes Service (AKS)**. As with the Container Apps deployment, one pipeline creates the whole environment: cluster, database, secrets, HTTPS and the applications.

When it finishes, the Azure portal shows **three resource groups and eighteen resources**. This article explains how the deployment works, what each of those resources is for, what costs money, and what you should leave alone.

## Container Apps or AKS?

Both options run the same four applications on the same Azure SQL schema. The difference is how much of the platform you operate yourself.

| | Container Apps | AKS |
|---|---|---|
| **Choose it when** | You need one customer environment with little to operate | Kubernetes is required, you need more control over networking, or you plan to run several environments on one cluster |
| **You look after** | The application and its settings | Also Kubernetes upgrades, the gateway, certificates and cluster monitoring |
| **Validation** | Azure runs the platform | The cluster configuration becomes part of the validated system |

**If nothing requires Kubernetes, choose Container Apps.** See *Deploying GxPAuditTrailReview on Azure - Container Apps*. The AKS pipeline creates one cluster per resource group. Private networking and several environments on one cluster are possible on AKS, but they need extra configuration.

## How the parts work together

```text
User --HTTPS--> pip-atr-gateway (static public IP)
                        |
                        v
    +------------- aks-atr (AKS cluster) -------------+
    |  Gateway --> WebApp / API / MCP        Worker   |
    +-------------------------------------------------+
         |              |              |              |
         v              v              v              v
     Azure SQL      Key Vault     Container     Log Analytics
      (data)        (secrets)      registry        (logs)
                                  (images)
```

| Component | Role |
|---|---|
| **WebApp** | The user interface, where reviewers work |
| **Integration Hub API** | Accepts uploads from other systems, protected by an API key |
| **Worker Service** | Processes every API upload and web uploads over 50 MB, and polls FTP when it is enabled. It cannot be reached from the internet: it takes its jobs from the database. |
| **MCP server** (optional) | Read-only data exploration for QA, protected by a key |

Four more details explain much of what you see in the portal:

- **No SQL password exists.** The applications sign in to Azure SQL and read Key Vault as one managed identity. Kubernetes proves that a pod may use that identity (*workload identity*).
- **Pulling images uses a different identity.** The nodes download images from the registry with their own *kubelet* identity.
- **The Gateway uses the Kubernetes Gateway API**, through the AKS application routing implementation. It is the successor to the add-on's managed NGINX, whose Azure support ended in November 2026. cert-manager requests the HTTPS certificates from Let's Encrypt.
- **The gateway IP is static.** It is reserved before the applications are deployed, so you can set up DNS in advance, and it stays the same if the Gateway is recreated.

## Running the pipeline

### One-time setup

1. **Create an Azure Resource Manager service connection** named `atr-azure`. Its identity needs **Owner**, or **Contributor plus User Access Administrator**, because the pipeline creates role assignments. If the pipeline is to create the resource group, it needs this access on the subscription.
2. **Create an Environment** named `atr-<resourceGroup>`, for example `atr-rg-gxpaudittrail-aks`. Choose resource type **None**, not Kubernetes: the cluster does not exist yet, and the pipeline does not need that link. Add an **approval check** so that you can review each stage that changes Azure and set up DNS before Rollout.
3. **Register the pipeline** from `/pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml`.
4. **Check the vCPU quota** in your region. The two default `Standard_D4ds_v5` nodes need 8 vCPUs, and node upgrades temporarily need 4 more. You need **12 available vCPUs** in both the *Ddsv5* family quota and the *Total Regional vCPUs* quota.

### Parameters

`adminEmail` is the only value you have to type. These are the most useful others:

| Parameter | Default | When to change it |
|---|---|---|
| `resourceGroup` | `rg-gxpaudittrail-aks` | To create a separate environment. It needs its own matching Environment in Azure DevOps. |
| `location` | `polandcentral` | Before the first run only. To use another region later, start with a new resource group. |
| `baseDomain` | `auto` | Set your own hostname, for example `atr.example.com`. `auto` uses `<gateway-ip>.nip.io`, a public DNS service, and is **for testing only**. Once you use your own hostname, enter it on every run. |
| `aksSkuTier` | `Standard` | Choose `Free` for tests. It has no uptime SLA. Check this on every run: leaving it on `Standard` moves a Free cluster to the paid tier. |
| `nodeCount` | `2` | To change the number of nodes |

With your own hostname, the API uses `api.<baseDomain>` and the MCP server uses `mcp.<baseDomain>`. Point an A record for each name to the gateway IP that Provision prints. [Using your own domain](#using-your-own-domain) explains each step.

### What each stage does

1. **Provision** creates the Azure resources, grants the required roles, and creates the encryption key and initial admin password in Key Vault if they do not exist yet.
2. **Build** builds the application images and pushes them to the registry.
3. **Database** applies the SQL scripts and creates the database user for the applications' managed identity.
4. **Rollout** installs cert-manager and the Helm chart. On an update, **the Worker moves to the new version first**, so it is ready before the API accepts jobs in a new format. The pipeline checks that the Gateway received its static IP. The smoke tests then check the WebApp, the redirect from HTTP to HTTPS and, if deployed, the MCP server.

## What the pipeline creates

The screenshots come from a test deployment, with the subscription details hidden. The endings of names such as `d3vcunda` are derived from the resource group ID. This keeps names apart, and lets later runs find and update the same resources. Yours will be different.

| Resource group | What it contains | Who manages it |
|---|---|---|
| `rg-gxpaudittrail-aks` | The environment: cluster, data, secrets, images and logs | You, through the pipeline |
| `MC_rg-gxpaudittrail-aks_aks-atr-d3vcunda_polandcentral` | The cluster's virtual machines and networking | AKS |
| `NetworkWatcherRG` | Azure network monitoring for the region | Azure |

## 1. The main resource group: `rg-gxpaudittrail-aks`

This is the group you work with. The four applications are not listed here as separate resources, because they run **inside the AKS cluster**.

![Azure portal: the rg-gxpaudittrail-aks resource group with ten resources: container registry, Kubernetes service, Container Apps environment, SQL database, managed identity, key vault, Log Analytics workspace, data collection rule, public IP address and SQL server](images/azure-aks-resource-group.png)

### Applications and network

| Resource | What it is for |
|---|---|
| **`aks-atr-d3vcunda`**<br>Kubernetes service | **Where the applications run.** It hosts the WebApp, API, Worker and MCP server, together with the Gateway and cert-manager. If a container stops or crashes, Kubernetes tries to restart it. Its virtual machines are in the `MC_...` group. |
| **`pip-atr-gateway-d3vcunda`**<br>Public IP address | **The address users connect to.** With `baseDomain` set to `auto`, the WebApp is at `https://<IP>.nip.io`. Opening the IP address on its own does not work, because the Gateway routes requests by hostname. |
| **`acratrd3vcundack744`**<br>Container registry | **Stores the application images**: `atr-webapp`, `atr-api`, `atr-worker` and, if it is deployed, `atr-mcp`. The pipeline pushes them and the AKS nodes pull them. |

### Data and security

| Resource | What it is for |
|---|---|
| **`sql-atr-d3vcundack744`**<br>SQL server | **A logical server, not a virtual machine.** It controls sign-in and firewall rules for the database. It accepts only Microsoft Entra ID sign-in. It has a public endpoint that allows connections from Azure services, but a connection still needs an identity with database access. |
| **`GxPAuditTrail`**<br>SQL database | **The most important data in the environment**: users, systems, scans, results, signatures, settings and the job queue. Files queued for the Worker are stored here too. The default size is Standard S1. **Deleting this database can mean losing data.** |
| **`kv-atr-d3vcundack74`**<br>Key vault | **Stores two secrets.** `atr-admin-password` is the initial administrator password. `atr-encryption-key` protects secrets saved in the application, such as the SMTP password and AI keys, and is also used for API and MCP keys. **Do not change or delete the encryption key by hand**, or saved secrets and keys can stop working. A deleted vault can be recovered for 30 days. |
| **`id-atr-d3vcunda`**<br>Managed identity | **The applications' identity in Azure**, similar to an account without a password. It gives them access to Azure SQL and Key Vault. A federated credential allows only the `atr-app` service account in the `atr` namespace of this cluster to use it through Kubernetes. |

### Logs

| Resource | What it is for |
|---|---|
| **`log-atr-d3vcunda`**<br>Log Analytics workspace | **Stores technical logs and cluster data**, for 30 days by default. Container logs go to the `ContainerLogV2` table. This is **not** the application's GxP audit trail, which is stored in the SQL database. |
| **`MSCI-polandcentral-aks-atr-d3vcunda`**<br>Data collection rule | **Defines what is collected from the cluster and where it is sent**, in this case to `log-atr-d3vcunda`. It stores no logs itself. It must also be linked to the cluster, which the template does, so do not delete the rule or its link. |

### Not used by AKS

| Resource | Why it is there |
|---|---|
| **`cae-atr-d3vcunda`**<br>Container Apps environment | **Part of the foundation template that both deployment options share.** No Container Apps run in it here, and an empty environment of this type normally costs nothing. If you delete it, the next pipeline run creates it again. |

**`2 Succeeded`** next to *Deployments* refers to Azure resource deployments: the pipeline runs one for the shared foundation (`atr-foundation`) and one for the cluster (`atr-aks`). It shows that the Azure resources were created, **not that the applications work**. Helm installs those later, so check that the Rollout stage and its smoke tests passed, then open the application.

## 2. The node resource group: `MC_...`

AKS creates this group for the infrastructure the cluster needs. Its name combines the main resource group, the cluster name and the region. *Managed By* in the portal points to the cluster.

![Azure portal: the MC_ node resource group managed by aks-atr-d3vcunda, with seven resources: public IP address, network security group, two managed identities, virtual machine scale set, virtual network and load balancer](images/azure-aks-node-resource-group.png)

| Resource | What it is for |
|---|---|
| **`aks-system-28086531-vmss`**<br>Virtual machine scale set | **The cluster's nodes**: the virtual machines that run the applications and Kubernetes system components. By default there are two `Standard_D4ds_v5` machines running Azure Linux 3. They are **usually the largest cost**. The scale set is called `system` after its node pool, but the applications run on these nodes too. |
| **`kubernetes`**<br>Load balancer | **Passes incoming traffic from the gateway's public IP to the Gateway** in the cluster. By default, the cluster's outgoing internet traffic also goes through it. Kubernetes keeps its rules up to date. |
| **`abcddd72-ff84-4cea-b5d2-c42c3ae87d06`**<br>Public IP address | **An IP address that AKS manages**, normally for outgoing traffic, such as connections from the nodes and pods to Azure SQL. This is **not the application's address**. Users connect to `pip-atr-gateway-d3vcunda` in the main group. |
| **`aks-vnet-62266186`**<br>Virtual network | **The nodes' private network.** Pods use a separate overlay network, `10.244.0.0/16`, so their addresses are not taken from this network. |
| **`aks-agentpool-62266186-nsg`**<br>Network security group | **Network rules that filter traffic to the nodes.** AKS maintains the rules that its load balancer needs. |
| **`aks-atr-d3vcunda-agentpool`**<br>Managed identity | **The nodes' (kubelet) identity.** The pipeline gives it `AcrPull`, so the nodes can download images from the registry. The applications do not use it to sign in to SQL or Key Vault. |
| **`azurekeyvaultsecretsprovider-aks-atr-d3vcunda`**<br>Managed identity | **Created with the Key Vault add-on** that makes secrets available to pods. In this setup the add-on reads Key Vault as `id-atr-d3vcunda`, so this second identity is not given access to the vault. |

**Do not change or delete anything in this group by hand.** AKS may overwrite your changes, and they can break the cluster. Make changes through the AKS resource, the Bicep template or the pipeline. When the cluster is deleted, AKS removes this group too.

## 3. The network monitoring group: `NetworkWatcherRG`

Azure normally creates this group automatically when a virtual network is first created or updated in a region. It is not part of GxPAuditTrailReview, and the pipeline does not create it directly.

![Azure portal: the NetworkWatcherRG resource group with one resource, NetworkWatcher_polandcentral](images/azure-aks-network-watcher-resource-group.png)

| Resource | What it is for |
|---|---|
| **`NetworkWatcher_polandcentral`**<br>Network Watcher | **Azure's network monitoring and troubleshooting tools for this region**, such as connection checks and packet capture. It does not carry application traffic. Other networks in the same subscription and region can use it too. |

Having Network Watcher enabled normally costs nothing, but some of its features, such as flow logs, can. **Leave this group in place.** It is shared across the subscription, so it is not removed with the AKS environment.

## Opening the application

1. Open the successful pipeline run and find the `WebApp:` address near the end of the *Install cert-manager and the atr chart* step in Rollout. With `auto`, you can also copy the IP address of `pip-atr-gateway-...` in the main group and open `https://<IP>.nip.io`. Do not use the public IP in the `MC_...` group.
2. In the key vault, give your own account the **Key Vault Secrets User** role. Being a subscription Owner is not enough to read secrets. The role can take a few minutes to take effect.
3. Open the current version of the `atr-admin-password` secret. Sign in with that password and the `adminEmail` you used for the first deployment, then change the password. Key Vault keeps the old value, so store the new one safely. Using another email on a later run does not change the existing account.

If the browser shows a certificate warning, **do not enter your password**. Find out why first.

### Check these before real use

A successful pipeline run is a good start, but also check the following on every new environment, using test data only:

- The user login log shows real client IP addresses, not internal ones that start with `10.`.
- A file over 50 MB is processed by the Worker.
- An upload of about 700 MB works through both the WebApp and the API.
- If the Worker restarts during a job, that job goes back in the queue and finishes.
- New container logs appear in `ContainerLogV2`. Allow 10 to 15 minutes after the first deployment.

## Using your own domain

To replace the `nip.io` test addresses, you need to do two things: **add DNS records** at your DNS provider, and **run the AKS pipeline with `baseDomain` set**. DNS alone is not enough. The Gateway only accepts the hostnames from the last deployment, and the certificates are issued for those same names.

You do not need to change anything in the Azure portal. Leave the public IP's *DNS name* field empty, because it only creates a name that ends in `cloudapp.azure.com`.

The examples below use `demo.example.com` as `baseDomain` and `203.0.113.10` as the gateway IP. **Replace both with your own values.** To find the IP, look at the Provision log or open `pip-atr-gateway-...` in the main resource group. Do not use the public IP in the `MC_...` group.

### Step 1: Add the DNS records

Sign in to the provider that hosts your domain's DNS zone. This may not be the company you bought the domain from. In the `example.com` zone, add:

| Type | Name | Value | Used by |
|---|---|---|---|
| A | `demo` | `203.0.113.10` | WebApp |
| A | `api.demo` | `203.0.113.10` | API |
| A | `mcp.demo` | `203.0.113.10` | MCP server |

- **Names:** if your provider asks for full names, enter, for example, `api.demo.example.com`. Leave out `mcp.demo` only if you deploy with `deployMcp` turned off.
- **Existing records:** use a hostname that is not already in use. Do not change the records for the main domain or `www`. Do not add AAAA or CNAME records for these three names.
- **CAA records:** these limit who can issue certificates for a domain. If any apply to these names, including those set on the main domain, they must allow `letsencrypt.org`. If there are none, you do not need to add one.
- **DNS proxies:** if your provider can proxy traffic, as Cloudflare does, turn the proxy off for these records (*DNS only*). Otherwise, the login log may show the proxy's IP addresses instead of your users'.

### Step 2: Check DNS

Each name should return **only** the gateway IP. Leave out `mcp.demo` if you did not add it:

```powershell
"demo","api.demo","mcp.demo" | ForEach-Object { Resolve-DnsName "$_.example.com" -Type A -Server 8.8.8.8 }
```

If you looked up a name before adding its record, DNS servers may remember the "does not exist" answer for a while. How long depends on the DNS zone's settings. If a name is not found, wait and try again. **Do not continue until every name returns the right address.**

### Step 3: Run the pipeline

**If the environment already exists**, run `pipeline-deploy-on-azure-cloud-container-aks.yml` with these settings:

- `baseDomain`: `demo.example.com`, without `https://`, a final `/`, or the `api.` and `mcp.` prefixes
- **everything else**: the same as before, especially `resourceGroup`, `location`, `aksSkuTier`, `nodeCount` and `deployMcp`

Start a **new run**. *Rerun failed jobs* keeps the old settings.

**If this is the first deployment**, the gateway IP does not exist yet. Set `baseDomain` when you start the pipeline, then add and check the DNS records once Provision prints the IP. Approve Rollout only when every name returns that IP. Without an approval check, Rollout may start before DNS is ready. If the smoke tests fail for that reason, run the pipeline again with the same settings once DNS works.

The pipeline updates the Gateway and its routes. cert-manager then requests Let's Encrypt certificates, usually within a few minutes. Until they are ready, the browser may show a certificate error or fail to connect. **Do not sign in until HTTPS works without a warning.**

### Step 4: Check the result

```powershell
curl.exe -I https://demo.example.com
```

You should get a response with no certificate error, normally a `302` redirect to the sign-in page. Then check each address:

| Application | Address | What to expect |
|---|---|---|
| **WebApp** | `https://demo.example.com` | The sign-in page |
| **API** | `https://api.demo.example.com` | A `404` on the home page is normal. Integrations use this as the base address. |
| **MCP server** | `https://mcp.demo.example.com/mcp` | The address for MCP clients, which need a key. To check the server, open `https://mcp.demo.example.com/health`, which should return `200`. A `404` on the home page is normal. |

If you have `kubectl` access to the cluster, check the certificates too:

```powershell
kubectl get certificate,challenge -n atr
```

Every certificate should show `READY` as `True`. Challenges are temporary, so it is normal to see none once the certificates are ready. If a certificate is not ready, check the DNS and CAA records first. If they are correct, this command can help you find the reason:

```powershell
kubectl describe certificate,challenge -n atr
```

### Before you switch

- **Set `baseDomain` on every deployment.** If it goes back to `auto`, the `nip.io` addresses return and your domain stops working. For a permanent address, you can change the default in the pipeline's YAML file. That default applies to every environment deployed with the file, so check the value before each run.
- **The old addresses stop working.** Update everything that uses them, including `BaseUrl` in the Console client, MCP clients and other integrations. Update users' bookmarks too.
- **Deploy when nobody is using the application.** A normal run deploys new images and restarts the applications. This signs users out and stops any file of about 10 to 50 MB that the WebApp is processing, so it must be uploaded again. A job that the Worker is processing goes back in the queue.
- **Keep the public IP while DNS points to it.** It is static and stays the same across deployments. If you delete it, the replacement will probably have a different address, and you will need to update the DNS records.

## What costs money

| Resource | What you pay for |
|---|---|
| **AKS nodes** (`MC_...`) | Virtual machines and their disks, usually the largest cost |
| **AKS control plane** | Nothing on `Free`; an hourly charge on `Standard`, which includes an uptime SLA |
| **SQL database** | The selected size. The logical SQL server has no separate charge. |
| **Container registry** | The registry tier, plus any storage beyond what it includes |
| **Public IP addresses, load balancer and network traffic** | Hourly charges and usage, depending on the resource |
| **Log Analytics** | Mainly the amount of data collected |
| **Key vault** | Operations, usually a small amount |
| **Managed identities and data collection rule** | Normally nothing. Log Analytics charges for the data collected. |

**The `Free` tier does not make the environment free.** It only removes the charge for the control plane. To see the whole cost in *Cost Management > Cost analysis*, include **both** the main group and the `MC_...` group. Recent charges can take time to appear.

When a test cluster is idle, and no uploads or jobs are running, you can stop it. Replace the name with your own cluster's:

```powershell
az aks stop --resource-group rg-gxpaudittrail-aks --name aks-atr-d3vcunda
```

This takes the application offline and stops the charges for the node virtual machines. **SQL, the registry, storage and public IP addresses still cost money.** Run the same command with `start` instead of `stop` before you use the application or run the pipeline again.

## Removing a test environment

If you use your own domain, **delete its DNS records for this environment first**. Otherwise, they keep pointing to an IP address that Azure may later give to someone else. Keep any records that you use for other services.

Then delete **only the main resource group**, `rg-gxpaudittrail-aks`. This also deletes the cluster, and AKS then removes the `MC_...` group. Do not delete the `MC_...` group yourself, and leave `NetworkWatcherRG` in place.

**This deletes the SQL database and everything else in the main group.** First check that you no longer need any of the data, and never do this to an environment that holds records you must keep. The key vault stays recoverable for 30 days. Reusing the same resource group name during that time can cause a name conflict.

## Pitfalls we hit, so you do not have to

- **`InsufficientVCPUQuota` during Provision.** Our test subscription had no available vCPUs in the *Ddsv5* family. Azure rejected the cluster before creating it, but the foundation, including SQL, already existed and was costing money. Increase both quotas, then use *Rerun failed jobs*. Using one node does not help if you have no vCPUs available, and another region needs a new resource group.
- **A blank hostname field.** Azure DevOps did not let us start a run while the hostname was blank, so the default is now `auto`.
- **Choosing Kubernetes for the Azure DevOps Environment.** Choose **None**. The Environment is only used for approvals and deployment history.

Also plan for these:

- **`nip.io` certificates can fail.** Let's Encrypt limits can be shared with other users of the service, and some company networks block it. For anything beyond a quick test, [use your own domain](#using-your-own-domain).
- **DNS must be ready before certificates can be issued.** If you use your own domain, wait until all three names resolve to the gateway IP before approving Rollout. If the smoke tests fail because DNS was not ready, run the pipeline again once it is.
- **Keep the WebApp and Worker at one replica each.** Extra WebApp replicas would break login cookies, and the Worker is designed to process one job at a time. A WebApp restart signs users out, and fails any upload of about 10 to 50 MB that it is processing.
- **Plan Kubernetes upgrades.** The template sets Kubernetes to 1.36, and only patch versions are upgraded automatically, in a weekly maintenance window. Before moving to a newer minor version, check that your cert-manager version supports it. If you upgrade the cluster outside the pipeline, update the template too.

## Honest limits

- **Test the deployment in your own environment.** Complete the checks above before you use it for real records. A successful pipeline run does not replace them.
- **There is only one copy of the WebApp and the Worker.** If a pod or node fails, that application is unavailable until Kubernetes starts it again. Two nodes and an AKS uptime SLA do not change this.
- **Azure SQL has a public endpoint**, with Entra-only sign-in and "Allow Azure services" turned on. Private networking needs changes to the templates and a build agent that can reach the private network.
- **Secrets are also stored in the cluster.** The Key Vault add-on copies the two secrets into a Kubernetes Secret so the applications can read them. Limit who can read Secrets in the cluster, as well as who can access the key vault.
- **Computer system validation is the customer's responsibility**, under your own quality system. Our Validation Package is a set of templates written around the manual SQL Server installation. Adapt your IQ/OQ evidence to AKS, including the cluster configuration, upgrades, gateway and certificates, and have QA approve it.

## Takeaway

Three resource groups can look like a lot for one application, but each has a clear purpose. **Work in the main group, let AKS manage the `MC_...` group, and leave `NetworkWatcherRG` to Azure.** Most importantly, protect the SQL database and the encryption key. The pipeline can recreate the infrastructure, but not your data or the original key.
