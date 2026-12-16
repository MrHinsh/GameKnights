#!/usr/bin/env pwsh
<#
.SYNOPSIS
    The one entry point developers and CI both run: build, test, package, deploy.

.DESCRIPTION
    Each pipeline step runs every step before it, so "-Target Test" restores, builds and tests.
    Run and Perf sit outside the pipeline.

      Setup            Check prerequisites (.NET SDK, WSL Containers, Azure CLI and sign-in)
      Restore, Build   Restore and build the solution
      Test             Unit, property, architecture and API tests; Bicep lint (no containers)
      IntegrationTest  Module tests against SQLite, as deployed (no containers)
      E2E              Playwright journeys against the app
      Package          Container image
      Plan             What Setup-Environment.ps1 would change in Azure and Auth0 (changes nothing)
      Deploy           Set up Azure and Auth0 (Setup-Environment.ps1), then deploy the app (needs -Environment)
      Smoke            Validate Azure and Auth0, then check the deployed app's health
      Run              Start the Aspire AppHost for local development
      Perf             Vote-close spike test, on demand
      Version          Print the version GitVersion gives this commit (pass it as -Version to an export)

.EXAMPLE
    ./Build.ps1 -Target Test
.EXAMPLE
    ./Build.ps1 -Target Deploy -Environment myclub
#>
[CmdletBinding()]
param(
    [ValidateSet('Setup', 'Restore', 'Build', 'Test', 'IntegrationTest', 'E2E', 'Package', 'Plan', 'Deploy', 'Smoke', 'Run', 'Perf', 'Version')]
    [string]$Target = 'Test',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    # Name of the deployment; its settings are in infra/environments/<Environment>.json.
    [string]$Environment,

    # Skip the confirmation before Deploy (CI on main only).
    [switch]$Yes,

    # The version to stamp on everything built, as "<semver>+<short sha>" (e.g. 0.0.336+ce8ce9f).
    # Needed when building from a `git archive` export with no .git folder; compute it first in the
    # real repo with ./Build.ps1 -Target Version. Also read from $env:GAMEKNIGHTS_VERSION.
    # Without either, GitVersion works it out from git, or the build falls back to 0.0.0-local.
    [string]$Version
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

# The version, worked out once per run: -Version, then $env:GAMEKNIGHTS_VERSION, then GitVersion
# (only where there is a .git), then 0.0.0-local. Every dotnet build, test and publish gets it.
function Resolve-AppVersion {
    $given = if ($Version) { $Version } elseif ($env:GAMEKNIGHTS_VERSION) { $env:GAMEKNIGHTS_VERSION } else { $null }
    if (-not $given -and (Test-Path (Join-Path $Root '.git'))) {
        $env:DO_NOT_TRACK = '1'
        Push-Location $Root
        try {
            & dotnet tool restore *> $null
            $json = & dotnet tool run dotnet-gitversion 2>$null
            if ($LASTEXITCODE -eq 0) {
                $gv = ($json | Out-String) | ConvertFrom-Json
                $given = "$($gv.SemVer)+$($gv.ShortSha)"
            }
            else { Write-Host '  note GitVersion failed; using 0.0.0-local' -ForegroundColor DarkYellow }
        }
        finally { Pop-Location }
    }
    if (-not $given) { $given = '0.0.0-local' }
    $semVer, $sha = $given -split '\+', 2
    if ($semVer -notmatch '^(\d+)\.(\d+)\.(\d+)(-[0-9A-Za-z.-]+)?$') { throw "Version '$given' is not <semver>[+<sha>], e.g. 0.0.336+ce8ce9f." }
    $numeric = "$($Matches[1]).$($Matches[2]).$($Matches[3]).0"
    [pscustomobject]@{
        SemVer        = $semVer
        Informational = if ($sha) { "$semVer+$sha" } else { $semVer }
        Properties    = @("-p:Version=$semVer", "-p:AssemblyVersion=$numeric", "-p:FileVersion=$numeric",
            "-p:InformationalVersion=$(if ($sha) { "$semVer+$sha" } else { $semVer })", '-p:IncludeSourceRevisionInInformationalVersion=false')
    }
}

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
    # Aspire runs a local container (smtp4dev) and Package builds a container image: on Windows with
    # WSL Containers, elsewhere (CI's Linux runners) with Docker. The database is SQLite, so tests need none.
    $needsContainers = $Target -in 'E2E', 'Package', 'Plan', 'Deploy', 'Smoke', 'Run'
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
    if ($Target -eq 'Deploy') {
        # Only main is ever deployed: a clean checkout whose commit is exactly origin/main.
        & git fetch --quiet origin main
        $head = (& git rev-parse HEAD).Trim()
        $main = (& git rev-parse origin/main).Trim()
        if ($head -ne $main) { $problems += "Deploy refused: only main is deployed. HEAD is $head, origin/main is $main." }
        elseif (& git status --porcelain --untracked-files=no) { $problems += 'Deploy refused: the checkout has uncommitted changes; only main as committed is deployed.' }
        else { Write-Host "  ok  Deploying origin/main ($main)" }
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
    Write-Host "  version $($AppVersion.Informational)"
    Invoke-Native dotnet (@('build', $Solution, '-c', $Configuration, '--no-restore') + $AppVersion.Properties)
}

function Invoke-TestProject([string]$Project, [switch]$AllowNoTests) {
    $path = Join-Path $Root "tests/$Project/$Project.csproj"
    $arguments = @('test', '--project', $path, '-c', $Configuration, '--no-build') + $AppVersion.Properties
    # Exit code 8 means no tests ran; allowed only for projects whose tests come in a later story.
    if ($AllowNoTests) { $arguments += @('--ignore-exit-code', '8') }
    Invoke-Native dotnet $arguments
}

function Invoke-Test {
    Write-Step 'Test: unit, property, architecture, API'
    Invoke-TestProject 'Unit'
    Invoke-TestProject 'Property'
    Invoke-TestProject 'Architecture'
    # The main test layer: every endpoint over HTTP against the real host in process, a SQLite club per test class.
    Invoke-TestProject 'Api'
    # Deploy refuses to run unless the architecture checks (Screaming, Hexagonal, Modular Monolith) passed in this run.
    $script:ArchitecturePassed = $true
    if ((Test-Command 'az') -and (Test-Path (Join-Path $Root 'infra/main.bicep'))) {
        Write-Step 'Test: Bicep lint'
        foreach ($file in 'main.bicep', 'vault.bicep') { Invoke-Native az @('bicep', 'lint', '--file', (Join-Path $Root "infra/$file")) }
    }
}

function Invoke-IntegrationTest {
    Write-Step 'IntegrationTest'
    Invoke-TestProject 'Integration'
}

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
    $script:E2EPassed = $true
    # A passing proof run records itself against the item it ran for, so no one records it by hand.
    $recordProof = Join-Path $Root '.specify/extensions/engineering-checks/scripts/record-proof.ps1'
    if ($Target -eq 'E2E' -and (Test-Path $recordProof) -and (Test-Path (Join-Path $Root '.specify/items/current.json'))) {
        & $recordProof -Root $Root -Summary 'Build.ps1 -Target E2E: every stage through E2E passed'
        if ($LASTEXITCODE -ne 0) { throw 'The end-to-end run passed but its proof was not recorded; see the message above.' }
    }
}

function Invoke-Package {
    Write-Step 'Package'
    Invoke-Native dotnet (@('publish', (Join-Path $Root 'src/Hosts/GameKnights.Host/GameKnights.Host.csproj'), '-c', $Configuration,
        '-o', (Join-Path $Artifacts 'app'), '/t:PublishContainer', ('-p:ContainerArchiveOutputPath=' + (Join-Path $Artifacts "app-image-$($AppVersion.SemVer).tar.gz")),
        "-p:ContainerImageTags=$($AppVersion.SemVer)") + $AppVersion.Properties)
    # The version travels inside the package too, so a deployed site can be matched to its build.
    Set-Content -Path (Join-Path $Artifacts 'app/version.txt') -Value $AppVersion.Informational -NoNewline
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
    if (-not $script:ArchitecturePassed -or -not $script:E2EPassed) {
        throw 'Deploy refused: the unit, property, architecture and end-to-end tests must all pass in this same run first.'
    }
    if (-not $Yes) {
        $answer = Read-Host "Create or update $Environment in Azure and Auth0, and deploy the app? (y/N)"
        if ($answer -notin 'y', 'Y', 'yes') { throw 'Deploy cancelled.' }
    }
    & $setup -Environment $Environment -NonInteractive:$Yes

    $settings = Get-Content (Join-Path $Root "infra/environments/$Environment.json") -Raw | ConvertFrom-Json
    $zip = Join-Path $Artifacts "app-$($AppVersion.SemVer).zip"
    Write-Host "  deploying $($AppVersion.Informational) from $zip"
    Compress-Archive -Path (Join-Path $Artifacts 'app/*') -DestinationPath $zip -Force
    # Setup may have just restarted the site, and the first zip deploy then often fails: try once more.
    $deploy = @('webapp', 'deploy', '-g', $settings.resourceGroup, '--name', $settings.name, '--src-path', $zip, '--type', 'zip')
    try { Invoke-Native az $deploy }
    catch {
        Write-Host '  first deploy attempt failed; retrying in 30 seconds' -ForegroundColor DarkYellow
        Start-Sleep -Seconds 30
        Invoke-Native az $deploy
    }

    # App Service caches Key Vault references and can go on serving a rotated secret's old value
    # (seen 2026-12-10 with Bgg--Token): make it read every reference again now.
    $sub = (az account show --query id -o tsv).Trim()
    $refresh = "https://management.azure.com/subscriptions/$sub/resourceGroups/$($settings.resourceGroup)/providers/Microsoft.Web/sites/$($settings.name)/config/configreferences/appsettings/refresh?api-version=2022-03-01"
    Invoke-Native az @('rest', '--method', 'post', '--url', $refresh)
    Invoke-Native az @('webapp', 'restart', '-g', $settings.resourceGroup, '--name', $settings.name)
}

function Invoke-Smoke {
    if (-not $Environment) { throw 'Smoke needs -Environment <name>.' }
    Write-Step "Smoke: $Environment"
    & (Join-Path $Root 'Setup-Environment.ps1') -Environment $Environment -Validate -NonInteractive
    if ($LASTEXITCODE -ne 0) { throw "$Environment is not set up as it should be." }
    $settings = Get-Content (Join-Path $Root "infra/environments/$Environment.json") -Raw | ConvertFrom-Json
    $site = if ($settings.customDomain) { "https://$($settings.customDomain)" } else { "https://$($settings.name).azurewebsites.net" }
    # /health answers 503 while a fresh start readies the database in the background: wait up to 5 minutes.
    $deadline = (Get-Date).AddMinutes(5)
    do {
        $health = Invoke-WebRequest "$site/health" -SkipHttpErrorCheck
        if ($health.StatusCode -ne 503 -or (Get-Date) -gt $deadline) { break }
        Write-Host "  ..  $site/health answered 503 (starting up); waiting"
        Start-Sleep -Seconds 10
    } while ($true)
    if ($health.StatusCode -ne 200) { throw "$site/health answered $($health.StatusCode)." }
    Write-Host "  ok  $site/health, version $($health.Headers['X-App-Version'])"
}

$AppVersion = Resolve-AppVersion
if ($Target -eq 'Version') { Write-Output $AppVersion.Informational; return }
Write-Host "Version $($AppVersion.Informational)" -ForegroundColor Green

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
