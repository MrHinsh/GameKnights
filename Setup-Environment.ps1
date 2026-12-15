#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Create, update or validate one club's environment: Azure and Auth0 together.

.DESCRIPTION
    Settings come from infra/environments/<Environment>.json; blank ones are asked for and saved
    back. Secrets never touch that file: they live in the environment's Key Vault. In order:

      1. Key Vault          vault.bicep, so keys have somewhere to go first
      2. Keys               any missing key is asked for (or generated) and stored in the vault
      3. Azure              main.bicep: web app (App Service B1), storage, monitoring
      4. Auth0              the application, its sign-in methods and the MCP API (Management API)
      5. App settings       Auth0 and database keys written to the vault for the web app

    -WhatIf shows what would change and changes nothing. -Validate does the same and fails
    if anything is missing or different.

.EXAMPLE
    ./Setup-Environment.ps1 -Environment myclub
.EXAMPLE
    ./Setup-Environment.ps1 -Environment myclub -Validate
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Environment,

    # Show what would change; change nothing.
    [switch]$WhatIf,

    # Like -WhatIf, but exit 1 when anything is missing or different.
    [switch]$Validate,

    # Azure subscription name or id; never stored in the repository. Defaults to the one az is signed in to.
    [string]$Subscription,

    # The deployment's private values for the vault, in a git-ignored file. Default: private/<Environment>.secrets.json.
    [string]$SecretsFile,

    # Never prompt (CI): fail when a setting or key is missing.
    [switch]$NonInteractive
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$Root = $PSScriptRoot
$Infra = Join-Path $Root 'infra'
. (Join-Path $Infra 'Auth0.ps1')

$readOnly = $WhatIf -or $Validate
$findings = [System.Collections.Generic.List[object]]::new()

function Write-Step([string]$Name) { Write-Host "`n=== $Name ===" -ForegroundColor Cyan }

function Add-Finding([string]$Area, [string]$Item, [string]$State, [string]$Detail) {
    $findings.Add([pscustomobject]@{ Area = $Area; Item = $Item; State = $State; Detail = $Detail })
    $colour = @{ ok = 'Green'; missing = 'Yellow'; different = 'Yellow'; created = 'Cyan'; updated = 'Cyan' }[$State] ?? 'Gray'
    Write-Host ("  {0,-9} {1}: {2}" -f $State, $Item, $Detail) -ForegroundColor $colour
}

function Invoke-Az([string[]]$Arguments, [switch]$Quiet) {
    # Warnings go to stderr; keep them out of the values this returns.
    $errFile = New-TemporaryFile
    try {
        $out = & az @Arguments 2> $errFile
        if ($LASTEXITCODE -ne 0) { throw "az $($Arguments -join ' ') failed:`n$(Get-Content $errFile -Raw)" }
    }
    finally { Remove-Item $errFile -Force }
    if (-not $Quiet) { $out }
}

function Read-Answer([string]$Prompt, [switch]$Secret) {
    if ($NonInteractive) { throw "Missing: $Prompt. Run once interactively, or set it first." }
    if ($Secret) { return (Read-Host -Prompt $Prompt -AsSecureString | ConvertFrom-SecureString -AsPlainText) }
    Read-Host -Prompt $Prompt
}

# --- Settings ---------------------------------------------------------------------------------

$settingsPath = Join-Path $Infra "environments/$Environment.json"
if (-not (Test-Path $settingsPath)) {
    throw "No settings for '$Environment'. Copy infra/environments/example.json to $settingsPath and edit it."
}
$settings = Get-Content $settingsPath -Raw | ConvertFrom-Json

$questions = @(
    @{ Path = 'resourceGroup'; Prompt = 'Azure resource group name'; Required = $true }
    @{ Path = 'keyVault'; Prompt = 'Key Vault name (unique across Azure, 3-24 letters, digits, dashes)'; Required = $true }
)
$changed = $false
foreach ($q in $questions) {
    $parts = $q.Path.Split('.')
    $holder = $settings
    if ($parts.Length -gt 1) { foreach ($p in $parts[0..($parts.Length - 2)]) { $holder = $holder.$p } }
    $leaf = $parts[-1]
    $q.Required = $q.ContainsKey('Required') -and $q.Required
    if ([string]::IsNullOrWhiteSpace($holder.$leaf) -and -not $q.Required -and $NonInteractive) { continue }
    if ([string]::IsNullOrWhiteSpace($holder.$leaf)) {
        $answer = Read-Answer ($q.Prompt + $(if ($q.Required) { '' } else { ' (Enter to skip for now)' }))
        if ($answer) { $holder.$leaf = $answer; $changed = $true }
        elseif ($q.Required) { throw "$($q.Prompt) is needed." }
    }
}
if ($changed) {
    $settings | ConvertTo-Json -Depth 5 | Set-Content $settingsPath
    Write-Host "Saved answers to $settingsPath (no secrets)."
}

$name = $settings.name

# --- Azure sign-in and resource group ---------------------------------------------------------

$secretsPath = if ($SecretsFile) { $SecretsFile } else { Join-Path $Root "private/$Environment.secrets.json" }
$fileSecrets = if (Test-Path $secretsPath) { Get-Content $secretsPath -Raw | ConvertFrom-Json } else { $null }
if (-not $Subscription -and $fileSecrets -and $fileSecrets.PSObject.Properties['Azure--Subscription']) { $Subscription = $fileSecrets.'Azure--Subscription' }

Write-Step "Azure: $($settings.resourceGroup)"
& az account show *> $null
if ($LASTEXITCODE -ne 0) { throw 'Not signed in to Azure. Run: az login' }
if ($Subscription) { Invoke-Az @('account', 'set', '--subscription', $Subscription) -Quiet }
$account = Invoke-Az @('account', 'show', '--query', 'name', '-o', 'tsv')
Write-Host "  Subscription: $account"
if (-not $Subscription -and -not $NonInteractive -and (Read-Host 'Use this subscription? (y/N)') -notin 'y', 'Y', 'yes') { throw 'Stopped. Sign in to the right one (az account set) or pass -Subscription.' }
$me = Invoke-Az @('account', 'show', '--query', 'user', '-o', 'json') | ConvertFrom-Json
$deployerType = if ($me.type -eq 'servicePrincipal') { 'ServicePrincipal' } else { 'User' }
$deployerId = if ($deployerType -eq 'User') {
    Invoke-Az @('ad', 'signed-in-user', 'show', '--query', 'id', '-o', 'tsv')
} else {
    Invoke-Az @('ad', 'sp', 'show', '--id', $me.name, '--query', 'id', '-o', 'tsv')
}

$groupExists = (Invoke-Az @('group', 'exists', '--name', $settings.resourceGroup)) -eq 'true'
if (-not $groupExists) {
    if ($readOnly) { Add-Finding 'Azure' 'Resource group' 'missing' "$($settings.resourceGroup) in $($settings.location)" }
    else {
        Invoke-Az @('group', 'create', '--name', $settings.resourceGroup, '--location', $settings.location, '--tags', 'app=board-game-club', "deployment=$name") -Quiet
        Add-Finding 'Azure' 'Resource group' 'created' $settings.resourceGroup
    }
}
else { Add-Finding 'Azure' 'Resource group' 'ok' $settings.resourceGroup }

# --- 1. Key Vault -----------------------------------------------------------------------------

Write-Step '1. Key Vault'
$vaultName = $null
if ($groupExists) {
    $vaultName = Invoke-Az @('keyvault', 'list', '-g', $settings.resourceGroup, '--query', "[?name=='$($settings.keyVault)'].name | [0]", '-o', 'tsv')
}
if ($readOnly) {
    if ($vaultName) { Add-Finding 'Azure' 'Key Vault' 'ok' $vaultName }
    else { Add-Finding 'Azure' 'Key Vault' 'missing' 'created first by vault.bicep' }
}
else {
    $vaultName = (Invoke-Az @('deployment', 'group', 'create', '-g', $settings.resourceGroup, '--name', "$name-vault",
            '--template-file', (Join-Path $Infra 'vault.bicep'),
            '--parameters', "name=$name", "vaultName=$($settings.keyVault)", "location=$($settings.location)", "deployerPrincipalId=$deployerId", "deployerPrincipalType=$deployerType",
            '--query', 'properties.outputs.vaultName.value', '-o', 'tsv'))
    Add-Finding 'Azure' 'Key Vault' 'ok' $vaultName
}

# --- 2. Keys ----------------------------------------------------------------------------------

Write-Step '2. Keys'
$keys = @(
    @{ Name = 'Site--CustomDomain'; Prompt = 'Custom domain, e.g. club.example.org'; Why = 'web address (blank: <name>.azurewebsites.net)' }
    @{ Name = 'Auth0--Domain'; Prompt = 'Auth0 tenant domain, e.g. myclub.eu.auth0.com'; Why = 'Auth0 tenant' }
    @{ Name = 'Auth0--ManagementClientId'; Prompt = 'Auth0 Management API application client id'; Why = 'lets setup manage Auth0' }
    @{ Name = 'Auth0--ManagementClientSecret'; Prompt = 'Auth0 Management API application client secret'; Why = 'lets setup manage Auth0' }
    @{ Name = 'Bgg--Token'; Prompt = 'BoardGameGeek API token'; Why = 'looks up games' }
)
$present = @()
if ($vaultName) {
    # A brand-new role assignment can take a minute to apply.
    for ($try = 0; ; $try++) {
        $list = & az keyvault secret list --vault-name $vaultName --query '[].name' -o json 2> $null
        if ($LASTEXITCODE -eq 0) { $present = @($list | ConvertFrom-Json); break }
        if ($try -ge 6) { throw "Can't read Key Vault $vaultName secrets." }
        Start-Sleep -Seconds 10
    }
}

function Get-Key([string]$Name) { Invoke-Az @('keyvault', 'secret', 'show', '--vault-name', $vaultName, '--name', $Name, '--query', 'value', '-o', 'tsv') }

function Set-Key([string]$Name, [string]$Value) {
    $file = New-TemporaryFile
    try {
        # From a file, so the value never appears on a command line.
        Set-Content -Path $file -Value $Value -NoNewline
        Invoke-Az @('keyvault', 'secret', 'set', '--vault-name', $vaultName, '--name', $Name, '--file', $file, '--encoding', 'utf-8', '--output', 'none') -Quiet
    }
    finally { Remove-Item $file -Force }
}

foreach ($k in $keys) {
    if ($present -contains $k.Name) { Add-Finding 'Keys' $k.Name 'ok' $k.Why; continue }
    if ($readOnly) { Add-Finding 'Keys' $k.Name 'missing' $k.Why; continue }
    if ($k.Name -eq 'Auth0--ManagementClientSecret' -and $present -notcontains 'Auth0--ManagementClientId') { Add-Finding 'Keys' $k.Name 'missing' 'after the Auth0 tenant is set'; continue }
    $given = $null
    if (-not $given -and $fileSecrets -and $fileSecrets.PSObject.Properties[$k.Name]) {
        $given = $fileSecrets.($k.Name)
        # Listed but blank in the file: deliberately left out, so don't ask.
        if (-not $given) { Add-Finding 'Keys' $k.Name 'missing' "$($k.Why) (blank in $secretsPath)"; continue }
    }
    # Never prompting: a key someone has to give stays missing, as a skipped setting does above.
    if (-not $given -and $k.Prompt -and $NonInteractive) { Add-Finding 'Keys' $k.Name 'missing' "$($k.Why) (not asked: -NonInteractive)"; continue }
    $value = if ($given) { $given } elseif ($k.Prompt) { Read-Answer "$($k.Prompt) (Enter to skip for now)" -Secret }
             else { -join ((48..57) + (65..90) + (97..122) + 33, 35, 37, 43 | Get-Random -Count 32 | ForEach-Object { [char]$_ }) }
    if (-not $value) { Add-Finding 'Keys' $k.Name 'missing' "$($k.Why) (skipped)"; continue }
    Set-Key $k.Name $value
    $present += $k.Name
    Add-Finding 'Keys' $k.Name 'created' $k.Why
}

# Browser notifications (board 19): the club's VAPID key pair for Web Push, made once. Changing it would cut off
# every browser that turned notifications on, so an existing pair is kept.
$vapidPresent = ($present -contains 'WebPush--PublicKey') -and ($present -contains 'WebPush--PrivateKey')
if ($vapidPresent) { Add-Finding 'Keys' 'WebPush--PublicKey, WebPush--PrivateKey' 'ok' 'browser notifications' }
elseif ($readOnly -or -not $vaultName) { Add-Finding 'Keys' 'WebPush--PublicKey, WebPush--PrivateKey' 'missing' 'browser notifications' }
else {
    $ec = [Security.Cryptography.ECDsa]::Create([Security.Cryptography.ECCurve+NamedCurves]::nistP256)
    try {
        $p = $ec.ExportParameters($true)
        $b64url = { param([byte[]]$b) [Convert]::ToBase64String($b).TrimEnd('=').Replace('+', '-').Replace('/', '_') }
        Set-Key 'WebPush--PublicKey' (& $b64url ([byte[]](@(4) + $p.Q.X + $p.Q.Y)))
        Set-Key 'WebPush--PrivateKey' (& $b64url $p.D)
    }
    finally { $ec.Dispose() }
    $present += 'WebPush--PublicKey', 'WebPush--PrivateKey'
    Add-Finding 'Keys' 'WebPush--PublicKey, WebPush--PrivateKey' 'created' 'browser notifications'
}

# Test sites only (FR-038d): the testers' account links and the scenario people's BGG usernames, from the git-ignored
# private/test-accounts.json and private/test-bgg-usernames.json, kept in the vault as compact JSON. The site adds
# them at start-up to the club it already has. Only an environment whose settings say "testSite": true gets them.
$isTestSite = $settings.PSObject.Properties['testSite'] -and [bool]$settings.testSite
$testKeys = @(
    @{ Name = 'Seed--TestAccounts'; File = 'private/test-accounts.json'; Why = 'testers'' account links (test site)' }
    @{ Name = 'Seed--BggUsernames'; File = 'private/test-bgg-usernames.json'; Why = 'scenario people''s BGG usernames (test site)' }
)
foreach ($t in $(if ($isTestSite -and $vaultName) { $testKeys } else { @() })) {
    $path = Join-Path $Root $t.File
    if (-not (Test-Path $path)) {
        $state = if ($present -contains $t.Name) { 'ok' } else { 'not used' }
        Add-Finding 'Keys' $t.Name $state "$($t.Why); no $($t.File) here, the vault's copy is kept"
        continue
    }
    $value = Get-Content $path -Raw | ConvertFrom-Json -AsHashtable | ConvertTo-Json -Depth 5 -Compress
    $current = if ($present -contains $t.Name) { Get-Key $t.Name } else { $null }
    if ($current -eq $value) { Add-Finding 'Keys' $t.Name 'ok' $t.Why; continue }
    $state = if ($current) { 'different' } else { 'missing' }
    if ($readOnly) { Add-Finding 'Keys' $t.Name $state $t.Why; continue }
    Set-Key $t.Name $value
    if ($present -notcontains $t.Name) { $present += $t.Name }
    Add-Finding 'Keys' $t.Name ($(if ($current) { 'updated' } else { 'created' })) $t.Why
}

# Deployment values kept in the vault, not the repository.
function Get-KeyOrBlank([string]$Name) { if ($present -contains $Name) { Get-Key $Name } else { '' } }
$customDomain = Get-KeyOrBlank 'Site--CustomDomain'
$auth0Domain = Get-KeyOrBlank 'Auth0--Domain'
$auth0ManagementClientId = Get-KeyOrBlank 'Auth0--ManagementClientId'
$siteUrl = if ($customDomain) { "https://$customDomain" } else { "https://$name.azurewebsites.net" }

# --- 3. Azure resources -----------------------------------------------------------------------

Write-Step '3. Azure resources'
$mainParameters = @(
    "name=$name", "location=$($settings.location)", "customDomain=$customDomain", "vaultName=$vaultName",
    "testAccounts=$(($isTestSite -and $present -contains 'Seed--TestAccounts').ToString().ToLowerInvariant())",
    "testBggUsernames=$(($isTestSite -and $present -contains 'Seed--BggUsernames').ToString().ToLowerInvariant())"
)
$outputs = $null
if (-not $vaultName) {
    Add-Finding 'Azure' 'Web app, storage, monitoring' 'missing' 'needs the vault first'
}
else {
    $common = @('-g', $settings.resourceGroup, '--name', "$name-main", '--template-file', (Join-Path $Infra 'main.bicep'),
        '--parameters') + $mainParameters
    if ($readOnly) {
        $preview = Invoke-Az (@('deployment', 'group', 'what-if') + $common + @('--result-format', 'ResourceIdOnly', '--no-pretty-print', '-o', 'json')) | ConvertFrom-Json
        foreach ($c in $preview.changes) {
            $state = switch ($c.changeType) { 'Create' { 'missing' } 'Modify' { 'different' } 'Delete' { 'different' } default { 'ok' } }
            Add-Finding 'Azure' ($c.resourceId -split '/')[-1] $state $c.changeType
        }
    }
    else {
        $outputs = (Invoke-Az (@('deployment', 'group', 'create') + $common + @('--query', 'properties.outputs', '-o', 'json')) | ConvertFrom-Json)
        Add-Finding 'Azure' 'Web app, storage, monitoring' 'updated' $outputs.siteUrl.value
    }
}

# --- 4. Auth0 ---------------------------------------------------------------------------------

Write-Step "4. Auth0: $auth0Domain"
if (-not $auth0Domain -or -not $auth0ManagementClientId) {
    Add-Finding 'Auth0' 'Tenant' 'missing' 'no Auth0 tenant in the settings yet'
}
elseif ($present -notcontains 'Auth0--ManagementClientSecret') {
    Add-Finding 'Auth0' 'Management access' 'missing' 'needs Auth0--ManagementClientSecret in the vault first'
}
else {
    Connect-Auth0 $auth0Domain $auth0ManagementClientId (Get-Key 'Auth0--ManagementClientSecret')
    foreach ($f in @(Get-Auth0Findings $settings.applicationName $siteUrl)) {
        if ($f.State -eq 'ok' -or $readOnly) { Add-Finding 'Auth0' $f.Item $f.State $f.Detail; continue }
        # Some settings have no Management API to set them (the CIMD switches): they are reported, set by hand.
        if (-not $f.Fix) { Add-Finding 'Auth0' $f.Item 'by hand' $f.Detail; continue }
        & $f.Fix $f
        Add-Finding 'Auth0' $f.Item ($(if ($f.State -eq 'missing') { 'created' } else { 'updated' })) $f.Detail
    }
}

# --- 5. App settings in the vault -------------------------------------------------------------

Write-Step '5. App settings'
$setupLink = $null
if ($readOnly) {
    foreach ($k in 'Auth0--ClientId', 'Auth0--ClientSecret') {
        Add-Finding 'Keys' $k ($(if ($present -contains $k) { 'ok' } else { 'missing' })) 'written by setup'
    }
}
elseif ($outputs) {
    if ($script:Auth0.Token -and $script:Auth0.ClientId) {
        $auth0Keys = Get-Auth0ClientKeys
        Set-Key 'Auth0--ClientId' $auth0Keys.ClientId
        Set-Key 'Auth0--ClientSecret' $auth0Keys.ClientSecret
    }
    else { Add-Finding 'Keys' 'Auth0--ClientId, Auth0--ClientSecret' 'missing' 'after Auth0 is set up' }
    Add-Finding 'Keys' 'Auth0 keys' 'updated' 'for the web app'
    # The first-organiser link: made once; it stops working when the club is set up.
    if ($present -notcontains 'Organiser--SetupToken') {
        Set-Key 'Organiser--SetupToken' ([Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24)).ToLowerInvariant())
        $present += 'Organiser--SetupToken'
        Add-Finding 'Keys' 'Organiser--SetupToken' 'created' 'first-organiser link'
    }
    $setupLink = "$siteUrl/setup/$(Get-Key 'Organiser--SetupToken')"
    # App Service caches Key Vault references (a key that didn't exist yet stays unresolved), so
    # refresh them, then restart so the web app picks up the new values.
    $siteId = Invoke-Az @('webapp', 'show', '-g', $settings.resourceGroup, '--name', $outputs.siteName.value, '--query', 'id', '-o', 'tsv')
    Invoke-Az @('rest', '--method', 'post', '--url', "https://management.azure.com$siteId/config/configreferences/appsettings/refresh?api-version=2022-03-01") -Quiet
    Invoke-Az @('webapp', 'restart', '-g', $settings.resourceGroup, '--name', $outputs.siteName.value) -Quiet
}

# --- Summary ----------------------------------------------------------------------------------

$problems = @($findings | Where-Object State -In 'missing', 'different')
Write-Host ''
if ($problems.Count -eq 0) { Write-Host "$Environment is set up: $siteUrl" -ForegroundColor Green }
else {
    Write-Host "$($problems.Count) thing(s) missing or different in $Environment." -ForegroundColor Yellow
    if ($Validate) { exit 1 }
    if ($WhatIf) { Write-Host "Run without -WhatIf to fix them: ./Setup-Environment.ps1 -Environment $Environment" }
}
if ($setupLink) {
    # Works once: the first person to open it signs in and becomes the club's organiser.
    Write-Host "First-organiser link: $setupLink" -ForegroundColor Cyan
}
