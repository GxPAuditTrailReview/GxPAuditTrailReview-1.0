{{/* Common labels. */}}
{{- define "atr.labels" -}}
app.kubernetes.io/name: atr
app.kubernetes.io/instance: {{ .Release.Name }}
app.kubernetes.io/version: {{ .Chart.AppVersion | quote }}
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ printf "%s-%s" .Chart.Name .Chart.Version }}
{{- end -}}

{{/* Selector labels of one component: (dict "root" $ "name" "webapp"). */}}
{{- define "atr.selector" -}}
app.kubernetes.io/name: atr
app.kubernetes.io/instance: {{ .root.Release.Name }}
app.kubernetes.io/component: {{ .name }}
{{- end -}}

{{/* Image of one component: (dict "root" $ "app" .Values.apps.webapp). */}}
{{- define "atr.image" -}}
{{- $tag := .app.imageTag | default .root.Values.image.tag | required "image.tag is required" -}}
{{- printf "%s/%s:%s" (required "image.registry is required" .root.Values.image.registry) .app.repository $tag -}}
{{- end -}}

{{/*
Azure SQL connection string. Same as apps.bicep except the authentication mode: on AKS the
token comes from workload identity (the projected service-account token the webhook injects,
with AZURE_CLIENT_ID / AZURE_TENANT_ID / AZURE_FEDERATED_TOKEN_FILE), not from the Container
Apps managed-identity endpoint. Needs Microsoft.Data.SqlClient.Extensions.Azure, which the
WebApp, API and Worker already reference.
*/}}
{{- define "atr.connectionString" -}}
{{- printf "Server=tcp:%s,1433;Database=%s;Authentication=Active Directory Workload Identity;User Id=%s;Encrypt=True;TrustServerCertificate=False;MultipleActiveResultSets=True" (required "sql.serverFqdn is required" .Values.sql.serverFqdn) .Values.sql.database (required "azure.identityClientId is required" .Values.azure.identityClientId) -}}
{{- end -}}

{{/* Name of the Kubernetes Secret the CSI driver syncs from Key Vault. */}}
{{- define "atr.secretName" -}}
{{ .Release.Name }}-secrets
{{- end -}}

{{/* Name of the Gateway. AKS names what it creates for it <this name>-approuting-istio. */}}
{{- define "atr.gatewayName" -}}
{{ .Release.Name }}-gateway
{{- end -}}

{{/* Public hostname of one app: (dict "root" $ "name" "webapp"). */}}
{{- define "atr.host" -}}
{{- required (printf "apps.%s.host is required" .name) (index .root.Values.apps .name).host -}}
{{- end -}}

{{/* TLS secret of one HTTPS listener: (dict "root" $ "name" "webapp"). */}}
{{- define "atr.tlsSecret" -}}
{{- if eq .root.Values.gateway.tls.mode "secret" -}}
{{ required "gateway.tls.secretName is required when gateway.tls.mode=secret" .root.Values.gateway.tls.secretName }}
{{- else -}}
{{ .root.Release.Name }}-{{ .name }}-tls
{{- end -}}
{{- end -}}
