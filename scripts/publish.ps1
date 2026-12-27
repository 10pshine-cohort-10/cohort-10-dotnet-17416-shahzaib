<#
.SYNOPSIS
  Builds the React app and publishes it together with the API into ./publish.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

npm --prefix "$root/client" ci
if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
npm --prefix "$root/client" run build
if ($LASTEXITCODE -ne 0) { throw 'The React build failed.' }
dotnet publish "$root/src/TaskManager.Api" -c Release -o "$root/publish"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
New-Item -ItemType Directory -Force "$root/publish/wwwroot" | Out-Null
Copy-Item -Recurse -Force "$root/client/dist/*" "$root/publish/wwwroot"
