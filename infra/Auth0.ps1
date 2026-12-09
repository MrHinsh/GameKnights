# Auth0 for one deployment, through the Auth0 Management API (no extra tools).
# Dot-sourced by Setup-Environment.ps1. Checks return findings; each fix runs only when asked,
# as & $finding.Fix $finding, so it gets its data from the finding itself.

$script:Auth0 = @{ Domain = $null; Token = $null; ClientId = $null }

function Connect-Auth0([string]$Domain, [string]$ClientId, [string]$ClientSecret) {
    $body = @{ grant_type = 'client_credentials'; client_id = $ClientId; client_secret = $ClientSecret; audience = "https://$Domain/api/v2/" }
    $script:Auth0.Domain = $Domain
    $script:Auth0.Token = (Invoke-RestMethod -Method Post -Uri "https://$Domain/oauth/token" -Body ($body | ConvertTo-Json) -ContentType 'application/json').access_token
}

function Invoke-Auth0([string]$Method, [string]$Path, $Body) {
    $params = @{
        Method      = $Method
        Uri         = "https://$($script:Auth0.Domain)/api/v2/$Path"
        Headers     = @{ Authorization = "Bearer $($script:Auth0.Token)" }
        ContentType = 'application/json'
    }
    if ($null -ne $Body) { $params.Body = ConvertTo-Json -InputObject $Body -Depth 10 }
    Invoke-RestMethod @params
}

function New-Finding([string]$Item, [string]$State, [string]$Detail, [scriptblock]$Fix, [hashtable]$Data = @{}) {
    [pscustomobject]@{ Area = 'Auth0'; Item = $Item; State = $State; Detail = $Detail; Fix = $Fix; Data = $Data }
}

# The sign-in methods FR-005 asks for: emailed one-time code, Google, Microsoft. No passwords.
$script:Auth0Connections = @(
    @{ Name = 'email'; Label = 'Emailed one-time code'; Enabled = $true
       Create = @{ name = 'email'; strategy = 'email'; options = @{ totp = @{ length = 6; time_step = 300 }; disable_signup = $false; brute_force_protection = $true } } }
    @{ Name = 'google-oauth2'; Label = 'Google'; Enabled = $true
       Create = @{ name = 'google-oauth2'; strategy = 'google-oauth2'; options = @{ email = $true; profile = $true } } }
    @{ Name = 'windowslive'; Label = 'Microsoft'; Enabled = $true
       Create = @{ name = 'windowslive'; strategy = 'windowslive'; options = @{ signin = $true; emails = $true } } }
    @{ Name = 'Username-Password-Authentication'; Label = 'Passwords'; Enabled = $false; Create = $null }
)

function Set-Auth0ConnectionForApp([string]$ConnectionId, [bool]$On) {
    Invoke-Auth0 Patch "connections/$ConnectionId/clients" @(@{ client_id = $script:Auth0.ClientId; status = $On }) | Out-Null
}

<#
.SYNOPSIS
    Compare the tenant with what the deployment needs. The application's keys are handed to
    $SaveKeys (client id, client secret) whenever fixes run, so Key Vault always holds them.
#>
function Get-Auth0Findings([string]$ApplicationName, [string]$SiteUrl) {
    $want = @{
        callbacks           = @("$SiteUrl/signin-oidc")
        allowed_logout_urls = @("$SiteUrl/signout-callback-oidc")
        web_origins         = @($SiteUrl)
    }

    $client = @(Invoke-Auth0 Get 'clients?app_type=regular_web&fields=client_id,name,callbacks,allowed_logout_urls,web_origins,jwt_configuration&include_fields=true&per_page=100') |
        ForEach-Object { $_ } | Where-Object name -EQ $ApplicationName | Select-Object -First 1
    $script:Auth0.ClientId = if ($client) { $client.client_id } else { $null }

    if (-not $client) {
        New-Finding 'Application' 'missing' "No Regular Web Application named '$ApplicationName'." {
            param($f)
            $made = Invoke-Auth0 Post 'clients' ($f.Data.Want + @{
                    name = $f.Data.Name; app_type = 'regular_web'; oidc_conformant = $true
                    token_endpoint_auth_method = 'client_secret_post'; grant_types = @('authorization_code', 'refresh_token')
                    # The web app checks ID tokens against the tenant's published keys, so RS256.
                    jwt_configuration = @{ alg = 'RS256' }
                })
            $script:Auth0.ClientId = $made.client_id
        } @{ Want = $want; Name = $ApplicationName }
    }
    else {
        $drift = @($want.Keys | Where-Object { (@($client.$_) -join ',') -ne ($want[$_] -join ',') })
        if ($drift) {
            New-Finding 'Application URLs' 'different' "$($drift -join ', ') not set for $SiteUrl." {
                param($f)
                Invoke-Auth0 Patch "clients/$($script:Auth0.ClientId)" $f.Data.Want | Out-Null
            } @{ Want = $want }
        }
        else { New-Finding 'Application' 'ok' "'$ApplicationName' with URLs for $SiteUrl" $null }

        $jwt = $client.PSObject.Properties['jwt_configuration']
        $alg = if ($jwt -and $jwt.Value -and $jwt.Value.PSObject.Properties['alg']) { $jwt.Value.alg } else { '' }
        if ($alg -ne 'RS256') {
            New-Finding 'ID token signing' 'different' "signed with '$alg'; the web app needs RS256." {
                Invoke-Auth0 Patch "clients/$($script:Auth0.ClientId)" @{ jwt_configuration = @{ alg = 'RS256' } } | Out-Null
            } $null
        }
        else { New-Finding 'ID token signing' 'ok' 'RS256' $null }
    }

    $connections = @(Invoke-Auth0 Get 'connections?per_page=100&fields=id,name&include_fields=true') | ForEach-Object { $_ }
    foreach ($spec in $script:Auth0Connections) {
        $connection = $connections | Where-Object name -EQ $spec.Name | Select-Object -First 1
        if (-not $connection) {
            if ($spec.Enabled) {
                New-Finding $spec.Label 'missing' "Connection '$($spec.Name)' does not exist." {
                    param($f)
                    $made = Invoke-Auth0 Post 'connections' $f.Data.Create
                    Set-Auth0ConnectionForApp $made.id $true
                } @{ Create = $spec.Create }
            }
            else { New-Finding $spec.Label 'ok' 'not set up' $null }
            continue
        }

        $isOn = $false
        if ($client) {
            $isOn = [bool](@((Invoke-Auth0 Get "connections/$($connection.id)/clients?take=100").clients) | Where-Object client_id -EQ $client.client_id)
        }
        $should = if ($spec.Enabled) { 'on' } else { 'off' }
        if ($isOn -eq $spec.Enabled) {
            New-Finding $spec.Label 'ok' "$should for the application" $null
        }
        else {
            New-Finding $spec.Label 'different' "should be $should for the application" {
                param($f)
                Set-Auth0ConnectionForApp $f.Data.Id $f.Data.On
            } @{ Id = $connection.id; On = $spec.Enabled }
        }
    }
}

function Get-Auth0ClientKeys {
    $secret = (Invoke-Auth0 Get "clients/$($script:Auth0.ClientId)?fields=client_id,client_secret&include_fields=true").client_secret
    @{ ClientId = $script:Auth0.ClientId; ClientSecret = $secret }
}
