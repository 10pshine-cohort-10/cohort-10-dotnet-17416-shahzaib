<#
.SYNOPSIS
  Analyses the C# and JavaScript code with SonarQube, including test coverage.
.EXAMPLE
  $env:SONAR_TOKEN = '<token>'; ./scripts/sonar.ps1
#>
param([string]$HostUrl = 'http://localhost:9000')

$ErrorActionPreference = 'Stop'
if (-not $env:SONAR_TOKEN) { throw 'Set the SONAR_TOKEN environment variable first.' }

function Invoke-Step([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Step failed with exit code $LASTEXITCODE." }
}

$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    Invoke-Step { dotnet tool restore }
    Invoke-Step { npm --prefix client ci }
    # ESLint findings are imported into SonarQube; lint errors must not stop the analysis.
    npm --prefix client run lint -- --format json --output-file eslint-report.json

    if (Test-Path TestResults) { Remove-Item -Recurse -Force TestResults }
    Invoke-Step {
        dotnet sonarscanner begin /k:"task-manager" /n:"Task Manager" `
            /d:sonar.host.url="$HostUrl" /d:sonar.token="$env:SONAR_TOKEN" `
            /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" `
            /d:sonar.eslint.reportPaths="client/eslint-report.json" `
            /d:sonar.exclusions="**/node_modules/**,**/dist/**,**/wwwroot/**,**/Migrations/**,database/**" `
            /d:sonar.coverage.exclusions="client/**,**/Program.cs"
    }
    Invoke-Step { dotnet build --no-incremental }
    Invoke-Step {
        dotnet test --no-build --results-directory TestResults --collect "XPlat Code Coverage" `
            -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=opencover
    }
    Invoke-Step { dotnet sonarscanner end /d:sonar.token="$env:SONAR_TOKEN" }
}
finally {
    Pop-Location
}
