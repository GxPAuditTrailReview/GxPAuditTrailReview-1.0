// AKS cluster for one customer environment: the alternative to the Container Apps rollout in
// apps.bicep. Deployed by pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml (stage Provision) right AFTER
// foundation.bicep, which still provides ACR, Key Vault, Azure SQL and the apps' user-assigned
// managed identity. The apps themselves are the Helm chart in deploy/helm/atr.
//
// What this adds on top of the foundation:
//   - the cluster, with OIDC issuer + workload identity, so pods sign in to Azure SQL and Key Vault
//     as the SAME managed identity the Container Apps use (Deploy-Database.ps1 already created
//     its contained DB user, and the pipeline already granted it Key Vault Secrets User);
//   - a federated credential on that identity for the chart's service account;
//   - add-ons: Key Vault Secrets Store CSI driver (secrets), Container Insights (logs to the
//     foundation's Log Analytics workspace, through a data collection rule);
//   - the managed Gateway API CRDs and the application routing Gateway API implementation
//     (GatewayClass approuting-istio). This replaces the add-on's managed NGINX, whose Azure
//     support ends in November 2026;
//   - a static public IP for the chart's Gateway, so the address is known before the Gateway
//     exists and DNS records survive the Gateway being recreated;
//   - planned maintenance windows for automatic patch-version and node-image upgrades, so
//     platform changes happen in a known window (GxP change control) and not at random.
//
// Role assignments (AcrPull for the kubelet identity, Network Contributor on this resource group
// for the cluster identity so it can attach the public IP, AKS RBAC Cluster Admin for the
// pipeline identity) are made by name in the pipeline, like the foundation's, rather than here.

targetScope = 'resourceGroup'

param location string = resourceGroup().location

@description('Name of the apps\' user-assigned managed identity (foundation output identityName).')
param identityName string

@description('Kubernetes namespace the chart is installed into. Must match the Helm release namespace.')
param appNamespace string = 'atr'

@description('Service account the pods run as. Must match serviceAccount.name in the chart.')
param serviceAccountName string = 'atr-app'

@description('Kubernetes minor version (AKS picks the patch, and the patch upgrade channel keeps it current). Must be supported by the certManagerVersion set in the pipeline: cert-manager 1.21 supports 1.33 to 1.36. Change it here to upgrade; if the cluster is upgraded by hand, update it too, or the next deployment asks for an older version and fails.')
param kubernetesVersion string = '1.36'

@description('VM size of the node pool. 4 vCPU / 16 GiB fits the four apps, including the Worker\'s large-file jobs.')
param nodeVmSize string = 'Standard_D4ds_v5'

@minValue(1)
param nodeCount int = 2

@description('Standard gives the uptime SLA; Free is fine for test environments.')
@allowed(['Free', 'Standard'])
param skuTier string = 'Standard'

@description('Day of the weekly maintenance window for automatic upgrades (UTC).')
@allowed(['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'])
param maintenanceDay string = 'Sunday'

@description('Start time (UTC, HH:mm) of the weekly maintenance window.')
param maintenanceStartTime string = '02:00'

var uniq = uniqueString(resourceGroup().id)
var clusterName = 'aks-atr-${take(uniq, 8)}'

// Same name foundation.bicep gives the workspace.
resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: 'log-atr-${take(uniq, 8)}'
}

resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' existing = {
  name: identityName
}

resource aks 'Microsoft.ContainerService/managedClusters@2026-03-01' = {
  name: clusterName
  location: location
  sku: { name: 'Base', tier: skuTier }
  identity: { type: 'SystemAssigned' }
  properties: {
    dnsPrefix: clusterName
    kubernetesVersion: kubernetesVersion
    // Entra ID sign-in with Azure RBAC; no static admin kubeconfig exists.
    aadProfile: { managed: true, enableAzureRBAC: true }
    disableLocalAccounts: true
    agentPoolProfiles: [
      {
        name: 'system'
        mode: 'System'
        count: nodeCount
        vmSize: nodeVmSize
        osType: 'Linux'
        // Explicit version: Azure Linux 2 node images were removed from 31 October 2026.
        osSKU: 'AzureLinux3'
        orchestratorVersion: kubernetesVersion
        type: 'VirtualMachineScaleSets'
        // Surge one node during upgrades so the single-replica Worker and WebApp get a new
        // place to start before their old node is drained.
        upgradeSettings: { maxSurge: '1' }
      }
    ]
    networkProfile: {
      networkPlugin: 'azure'
      networkPluginMode: 'overlay'
      networkPolicy: 'azure'
      podCidr: '10.244.0.0/16'
      serviceCidr: '10.0.0.0/16'
      dnsServiceIP: '10.0.0.10'
      loadBalancerSku: 'standard'
    }
    oidcIssuerProfile: { enabled: true }
    securityProfile: { workloadIdentity: { enabled: true } }
    // webAppRouting.enabled is left out on purpose: it turns on the add-on's NGINX controller.
    // The Gateway API implementation does not need it (az aks --enable-app-routing-istio does
    // not set it either). It cannot be combined with the Istio service mesh add-on.
    ingressProfile: {
      gatewayAPI: { installation: 'Standard' }
      webAppRouting: {
        gatewayAPIImplementations: { appRoutingIstio: { mode: 'Enabled' } }
      }
    }
    autoUpgradeProfile: {
      upgradeChannel: 'patch'
      nodeOSUpgradeChannel: 'NodeImage'
    }
    addonProfiles: {
      azureKeyvaultSecretsProvider: {
        enabled: true
        config: { enableSecretRotation: 'true', rotationPollInterval: '2m' }
      }
      omsagent: {
        enabled: true
        config: {
          logAnalyticsWorkspaceResourceID: logs.id
          useAADAuth: 'true'
        }
      }
    }
  }
}

// Container Insights with managed identity sign-in (useAADAuth) only collects data through a data
// collection rule associated with the cluster; the omsagent add-on alone sends nothing. Same
// shape as Microsoft's onboarding template (microsoft/Docker-Provider, onboarding-msi-bicep).
resource logRule 'Microsoft.Insights/dataCollectionRules@2022-06-01' = {
  name: take('MSCI-${location}-${clusterName}', 64)
  location: location
  kind: 'Linux'
  properties: {
    dataSources: {
      extensions: [
        {
          name: 'ContainerInsightsExtension'
          extensionName: 'ContainerInsights'
          streams: ['Microsoft-ContainerInsights-Group-Default']
          extensionSettings: {
            dataCollectionSettings: {
              interval: '5m'   // metrics and inventory only; container logs are continuous
              namespaceFilteringMode: 'Off'
              enableContainerLogV2: true
            }
          }
        }
      ]
    }
    destinations: {
      logAnalytics: [
        { name: 'ciworkspace', workspaceResourceId: logs.id }
      ]
    }
    dataFlows: [
      {
        streams: ['Microsoft-ContainerInsights-Group-Default']
        destinations: ['ciworkspace']
      }
    ]
  }
}

// The name is fixed by Container Insights. Deleting this stops log collection for the cluster.
resource logRuleAssociation 'Microsoft.Insights/dataCollectionRuleAssociations@2022-06-01' = {
  name: 'ContainerInsightsExtension'
  scope: aks
  properties: {
    description: 'Container Insights data collection for this AKS cluster.'
    dataCollectionRuleId: logRule.id
  }
}

// Lives in this resource group, not the AKS-managed node group, so it outlives the cluster. The
// chart's Gateway refers to it by name (gateway.publicIp in values.yaml).
resource gatewayIp 'Microsoft.Network/publicIPAddresses@2024-05-01' = {
  name: 'pip-atr-gateway-${take(uniq, 8)}'
  location: location
  sku: { name: 'Standard' }
  properties: {
    publicIPAllocationMethod: 'Static'
    publicIPAddressVersion: 'IPv4'
  }
}

// Workload identity: tokens issued to <appNamespace>/<serviceAccountName> are exchanged for the
// apps' managed identity.
resource federation 'Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials@2023-01-31' = {
  parent: appIdentity
  name: 'aks-${clusterName}'
  properties: {
    issuer: aks.properties.oidcIssuerProfile.issuerURL
    subject: 'system:serviceaccount:${appNamespace}:${serviceAccountName}'
    audiences: ['api://AzureADTokenExchange']
  }
}

var window = {
  maintenanceWindow: {
    schedule: { weekly: { intervalWeeks: 1, dayOfWeek: maintenanceDay } }
    durationHours: 4
    startTime: maintenanceStartTime
    utcOffset: '+00:00'
  }
}

resource k8sUpgradeWindow 'Microsoft.ContainerService/managedClusters/maintenanceConfigurations@2026-03-01' = {
  parent: aks
  name: 'aksManagedAutoUpgradeSchedule'
  properties: window
}

resource nodeOsUpgradeWindow 'Microsoft.ContainerService/managedClusters/maintenanceConfigurations@2026-03-01' = {
  parent: aks
  name: 'aksManagedNodeOSUpgradeSchedule'
  properties: window
}

output clusterName string = aks.name
output clusterId string = aks.id
output oidcIssuerUrl string = aks.properties.oidcIssuerProfile.issuerURL
output kubeletObjectId string = aks.properties.identityProfile.kubeletidentity.objectId
output clusterPrincipalId string = aks.identity.principalId
output gatewayIpName string = gatewayIp.name
output gatewayIpAddress string = gatewayIp.properties.ipAddress
output tenantId string = tenant().tenantId
