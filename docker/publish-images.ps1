<#
.SYNOPSIS
  Builds the four GxP Audit Trail images and pushes them to Docker Hub (adrkrz/gxpaudittrailreview).

.DESCRIPTION
  One repository, component in the tag: webapp-<Version>, api-<Version>, mcp-<Version>, worker-<Version>,
  plus a moving webapp-latest / api-latest / mcp-latest / worker-latest. The build context is the repository
  root (the Dockerfiles COPY from it), so the script switches there itself -- it can be run from any folder.
  docker/docker-compose.desktop-postgres.yml consumes these tags (ATR_VERSION selects the version).

  Run `docker login -u adrkrz` first (use a Docker Hub access token with Read & Write permission).

.EXAMPLE
  ./docker/publish-images.ps1 -Version 1.0
  ./docker/publish-images.ps1 -Version 1.0 -NoPush            # build only, to test locally
  ./docker/publish-images.ps1 -Version 1.0 -MultiArch         # amd64 + arm64 (buildx), pushes directly
#>
param(
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+(\.\d+)?([-.][0-9A-Za-z.]+)?$')] [string] $Version,
    [string] $Repository = 'adrkrz/gxpaudittrailreview',
    [switch] $NoPush,
    [switch] $MultiArch
)

$ErrorActionPreference = 'Stop'
if ($NoPush -and $MultiArch) { throw '-MultiArch pushes as part of the build; it cannot be combined with -NoPush.' }

$repoRoot = Split-Path -Parent $PSScriptRoot
$images = [ordered]@{
    webapp = 'AuditTrailReview.WebApp/Dockerfile'
    api    = 'AuditTrailReview.IntegrationHub.API/Dockerfile'
    mcp    = 'AuditTrailReview.McpServer/Dockerfile'
    worker = 'AuditTrailReview.IntegrationHub.WorkerService/Dockerfile'
}

Push-Location $repoRoot
try {
    foreach ($name in $images.Keys) {
        $versioned = "${Repository}:$name-$Version"
        $latest    = "${Repository}:$name-latest"
        Write-Host "==> $name ($versioned)" -ForegroundColor Cyan

        if ($MultiArch) {
            docker buildx build --platform linux/amd64,linux/arm64 -f $images[$name] -t $versioned -t $latest --push .
            if ($LASTEXITCODE -ne 0) { throw "buildx build/push failed for $name" }
            continue
        }

        docker build -f $images[$name] -t $versioned -t $latest .
        if ($LASTEXITCODE -ne 0) { throw "docker build failed for $name" }

        if (-not $NoPush) {
            foreach ($tag in $versioned, $latest) {
                docker push $tag
                if ($LASTEXITCODE -ne 0) { throw "docker push failed for $tag" }
            }
        }
    }
    Write-Host "Done. Tags: $($images.Keys | ForEach-Object { "$_-$Version" })" -ForegroundColor Green
}
finally {
    Pop-Location
}
