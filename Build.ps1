#!/usr/bin/env pwsh
<#
.SYNOPSIS
    The one entry point developers and CI both run: build, test, package, deploy.

.DESCRIPTION
    Each pipeline step runs every step before it, so "-Target Test" restores, builds and tests.
    Run and Perf sit outside the pipeline.

      Setup            Check prerequisites (.NET SDK, WSL Containers, Azure CLI and sign-in)
      Restore, Build   Restore and build the solution
      Test             Unit, property and architecture tests; Bicep lint (no containers)
      IntegrationTest  Module tests against SQL Server in a container
      E2E              Playwright journeys against the app
      Package          Container image
      Plan             What Setup-Environment.ps1 would change in Azure and Auth0 (changes nothing)
      Deploy           Set up Azure and Auth0 (Setup-Environment.ps1), then deploy the app (needs -Environment)
      Smoke            Validate Azure and Auth0, then check the deployed app's health
      Run              Start the Aspire AppHost for local development
      Perf             Vote-close spike test, on demand

.EXAMPLE
    ./Build.ps1 -Target Test
.EXAMPLE
    ./Build.ps1 -Target Deploy -Environment myclub
.EXAMPLE
    ./Build.ps1 -Target Deploy -Environment ssbg-sandbox -Scenario senario-democracy-01.json
    Deploys, then resets the site's data and seeds it from tests/assets/senario-democracy-01.json. Only for an
    environment whose settings file says "allowScenarios": true: it turns on development sign-in there.
#>
[CmdletBinding()]
param(
    [ValidateSet('Setup', 'Restore', 'Build', 'Test', 'IntegrationTest', 'E2E', 'Package', 'Plan', 'Deploy', 'Smoke', 'Run', 'Perf')]
    [string]$Target = 'Test',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    # Name of the deployment; its settings are in infra/environments/<Environment>.json.
    [string]$Environment,

    # Skip the confirmation before Deploy (CI on main only).
    [switch]$Yes,

    # Deploy only: a test scenario from tests/assets to reset the site's data to. Without it, Deploy turns
    # scenario seeding off again.
    [string]$Scenario
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$Root = $PSScriptRoot
$Solution = Join-Path $Root 'GameKnights.slnx'
$Artifacts = Join-Path $Root 'artifacts'

$BuildClock = [Diagnostics.Stopwatch]::StartNew()
function Format-Duration([TimeSpan]$Span) { '{0:00}:{1:00}' -f [math]::Floor($Span.TotalMinutes), $Span.Seconds }
function Write-Step([string]$Name) {
    Write-Host "`n=== $Name === (started $(Get-Date -Format 'HH:mm:ss'), $(Format-Duration $BuildClock.Elapsed) in)" -ForegroundColor Cyan
}

function Invoke-Native {
    param([string]$File, [string[]]$Arguments)
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File $($Arguments -join ' ') failed with exit code $LASTEXITCODE" }
}

function Test-Command([string]$Name) { [bool](Get-Command $Name -ErrorAction SilentlyContinue) }

function Invoke-Setup {
    Write-Step 'Setup: checking prerequisites'
    $problems = @()
    if (-not (Test-Command 'dotnet')) {
        $problems += '.NET SDK not found. Install .NET 10: https://dotnet.microsoft.com/download/dotnet/10.0'
    }
    else {
        $sdks = & dotnet --list-sdks
        if (-not ($sdks -match '^10\.')) { $problems += '.NET 10 SDK not found. Install it: https://dotnet.microsoft.com/download/dotnet/10.0' }
        else { Write-Host '  ok  .NET 10 SDK' }
    }
    # Aspire runs local containers (SQL Server standing in for Azure SQL, smtp4dev): on Windows with
    # WSL Containers, elsewhere (CI's Linux runners) with Docker. Every target from IntegrationTest on runs it.
    $needsContainers = $Target -in 'IntegrationTest', 'E2E', 'Package', 'Plan', 'Deploy', 'Smoke', 'Run'
    $containerProblem = $null
    if ($IsWindows) {
        $env:ASPIRE_CONTAINER_RUNTIME = 'wslc'
        if (-not (Test-Command 'wslc')) {
            $containerProblem = 'WSL Containers (wslc) not found. Update WSL to 3.0.4 or later: wsl --update'
        }
        else {
            & wslc info *> $null
            if ($LASTEXITCODE -ne 0) { $containerProblem = 'WSL Containers is installed but not working. Run: wslc info' }
            else { Write-Host '  ok  WSL Containers' }
        }
    }
    elseif (-not (Test-Command 'docker')) { $containerProblem = 'Docker not found (needed on Linux and macOS).' }
    else { Write-Host '  ok  Docker' }
    if ($containerProblem) {
        if ($needsContainers) { $problems += $containerProblem }
        else { Write-Host "  note $containerProblem (not needed for -Target $Target)" -ForegroundColor DarkYellow }
    }
    if ($Target -in 'Plan', 'Deploy', 'Smoke') {
        if (-not (Test-Command 'az')) { $problems += 'Azure CLI not found. Install it: https://aka.ms/installazurecli' }
        else {
            & az account show *> $null
            if ($LASTEXITCODE -ne 0) { $problems += 'Not signed in to Azure. Run: az login' }
            else { Write-Host '  ok  Azure CLI signed in' }
        }
    }
    if ($problems) {
        $problems | ForEach-Object { Write-Host "  fix $_" -ForegroundColor Yellow }
        throw "Prerequisites missing ($($problems.Count))."
    }
}

function Invoke-Restore { Write-Step 'Restore'; Invoke-Native dotnet @('restore', $Solution) }

function Invoke-Build {
    Write-Step 'Build'
    Invoke-Native dotnet @('build', $Solution, '-c', $Configuration, '--no-restore')
}

function Invoke-TestProject([string]$Project, [switch]$AllowNoTests) {
    $path = Join-Path $Root "tests/$Project/$Project.csproj"
    $arguments = @('test', '--project', $path, '-c', $Configuration, '--no-build')
    # Exit code 8 means no tests ran; allowed only for projects whose tests come in a later story.
    if ($AllowNoTests) { $arguments += @('--ignore-exit-code', '8') }
    Invoke-Native dotnet $arguments
}

function Invoke-Test {
    Write-Step 'Test: unit, property, architecture'
    Invoke-TestProject 'Unit'
    Invoke-TestProject 'Property'
    Invoke-TestProject 'Architecture'
    if ((Test-Command 'az') -and (Test-Path (Join-Path $Root 'infra/main.bicep'))) {
        Write-Step 'Test: Bicep lint'
        foreach ($file in 'main.bicep', 'vault.bicep') { Invoke-Native az @('bicep', 'lint', '--file', (Join-Path $Root "infra/$file")) }
    }
}

function Invoke-IntegrationTest { Write-Step 'IntegrationTest'; Invoke-TestProject 'Integration' }

function Invoke-E2E {
    Write-Step 'E2E'
    $playwright = Join-Path $Root "tests/E2E/bin/$Configuration/net10.0/playwright.ps1"
    if (Test-Path $playwright) {
        # On Linux the browser also needs system libraries.
        $install = if ($IsLinux) { @('install', '--with-deps', 'chromium') } else { @('install', 'chromium') }
        & $playwright @install | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Playwright browser install failed with exit code $LASTEXITCODE" }
    }
    Invoke-TestProject 'E2E'
}

function Invoke-Package {
    Write-Step 'Package'
    Invoke-Native dotnet @('publish', (Join-Path $Root 'src/Hosts/GameKnights.Host/GameKnights.Host.csproj'), '-c', $Configuration,
        '-o', (Join-Path $Artifacts 'app'), '/t:PublishContainer', ('-p:ContainerArchiveOutputPath=' + (Join-Path $Artifacts 'app-image.tar.gz')))
}

function Invoke-Deploy([switch]$WhatIf) {
    if (-not $Environment) { throw 'Deploy and Plan need -Environment <name>, e.g. -Environment myclub.' }
    $setup = Join-Path $Root 'Setup-Environment.ps1'
    if ($WhatIf) {
        Write-Step "Plan: $Environment"
        & $setup -Environment $Environment -WhatIf -NonInteractive:$Yes
        return
    }

    Write-Step "Deploy: $Environment"
    if (-not $Yes) {
        $answer = Read-Host "Create or update $Environment in Azure and Auth0, and deploy the app? (y/N)"
        if ($answer -notin 'y', 'Y', 'yes') { throw 'Deploy cancelled.' }
    }
    & $setup -Environment $Environment -NonInteractive:$Yes

    $settings = Get-Content (Join-Path $Root "infra/environments/$Environment.json") -Raw | ConvertFrom-Json
    $seedDir = Join-Path $Artifacts 'app/seed'
    Remove-Item $seedDir -Recurse -Force -ErrorAction SilentlyContinue
    if ($Scenario) {
        if (-not ($settings.PSObject.Properties['allowScenarios'] -and $settings.allowScenarios)) {
            throw "$Environment does not allow test scenarios: set ""allowScenarios"": true in infra/environments/$Environment.json for a test site only."
        }
        $source = Join-Path $Root "tests/assets/$Scenario"
        if (-not (Test-Path $source)) { throw "No scenario $Scenario in tests/assets." }
        New-Item -ItemType Directory -Force $seedDir | Out-Null
        Copy-Item $source $seedDir
    }

    $zip = Join-Path $Artifacts 'app.zip'
    Compress-Archive -Path (Join-Path $Artifacts 'app/*') -DestinationPath $zip -Force
    # Setup may have just restarted the site, and the first zip deploy then often fails: try once more.
    $deploy = @('webapp', 'deploy', '-g', $settings.resourceGroup, '--name', $settings.name, '--src-path', $zip, '--type', 'zip')
    try { Invoke-Native az $deploy }
    catch {
        Write-Host '  first deploy attempt failed; retrying in 30 seconds' -ForegroundColor DarkYellow
        Start-Sleep -Seconds 30
        Invoke-Native az $deploy
    }

    # A scenario resets the data and seeds it on start; dev sign-in lets testers sign in as its people.
    $scenarioSettings = 'Auth__UseDevelopmentSignIn', 'Database__ResetOnStart', 'Seed__Club', 'Seed__SheetFile'
    if ($Scenario) {
        Write-Host "  seeding $Environment from $Scenario (data reset on start, development sign-in on)" -ForegroundColor DarkYellow
        Invoke-Native az @('webapp', 'config', 'appsettings', 'set', '-g', $settings.resourceGroup, '--name', $settings.name, '--output', 'none', '--settings',
            'Auth__UseDevelopmentSignIn=true', 'Database__ResetOnStart=true', 'Seed__Club=Sheet', "Seed__SheetFile=seed/$Scenario")
    }
    else {
        Invoke-Native az (@('webapp', 'config', 'appsettings', 'delete', '-g', $settings.resourceGroup, '--name', $settings.name, '--output', 'none', '--setting-names') + $scenarioSettings)
    }
}

function Invoke-Smoke {
    if (-not $Environment) { throw 'Smoke needs -Environment <name>.' }
    Write-Step "Smoke: $Environment"
    & (Join-Path $Root 'Setup-Environment.ps1') -Environment $Environment -Validate -NonInteractive
    if ($LASTEXITCODE -ne 0) { throw "$Environment is not set up as it should be." }
    $settings = Get-Content (Join-Path $Root "infra/environments/$Environment.json") -Raw | ConvertFrom-Json
    $site = if ($settings.customDomain) { "https://$($settings.customDomain)" } else { "https://$($settings.name).azurewebsites.net" }
    $health = Invoke-WebRequest "$site/health" -SkipHttpErrorCheck
    if ($health.StatusCode -ne 200) { throw "$site/health answered $($health.StatusCode)." }
    Write-Host "  ok  $site/health"
}

$pipeline = 'Setup', 'Restore', 'Build', 'Test', 'IntegrationTest', 'E2E', 'Package', 'Plan', 'Deploy', 'Smoke'

switch ($Target) {
    'Run' {
        Invoke-Setup; Invoke-Restore; $Configuration = 'Debug'; Invoke-Build
        Write-Step 'Run: starting Aspire AppHost'
        Invoke-Native dotnet @('run', '--project', (Join-Path $Root 'src/Hosts/GameKnights.AppHost/GameKnights.AppHost.csproj'))
        return
    }
    'Perf' {
        Invoke-Restore; Invoke-Build
        Write-Step 'Perf: vote-close spike'
        Invoke-TestProject 'Perf'
        return
    }
}

$last = [array]::IndexOf($pipeline, $Target)
$timings = [System.Collections.Generic.List[object]]::new()
$steps = $pipeline[0..$last]
foreach ($step in $steps) {
    $stepClock = [Diagnostics.Stopwatch]::StartNew()
    Write-Host "`n>>> Stage $($timings.Count + 1) of $($steps.Count): $step" -ForegroundColor Magenta
    try {
    switch ($step) {
        'Setup' { Invoke-Setup }
        'Restore' { Invoke-Restore }
        'Build' { Invoke-Build }
        'Test' { Invoke-Test }
        'IntegrationTest' { Invoke-IntegrationTest }
        'E2E' { Invoke-E2E }
        'Package' { Invoke-Package }
        'Plan' { Invoke-Deploy -WhatIf }
        'Deploy' { Invoke-Deploy }
        'Smoke' { Invoke-Smoke }
    }
    }
    finally {
        $timings.Add([pscustomobject]@{ Stage = $step; Took = Format-Duration $stepClock.Elapsed })
        Write-Host "<<< $step took $(Format-Duration $stepClock.Elapsed)" -ForegroundColor Magenta    }
}
Write-Host "`nStage timings:" -ForegroundColor Green
$timings | Format-Table -AutoSize | Out-String | Write-Host
Write-Host "$Target completed in $(Format-Duration $BuildClock.Elapsed)." -ForegroundColor Green
