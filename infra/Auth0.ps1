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

    Get-Auth0McpApiFinding $SiteUrl
    Get-Auth0AssistantFindings $SiteUrl $connections
    Get-Auth0BrandingFinding $SiteUrl
}

<#
.SYNOPSIS
    What an AI assistant needs to sign in on its own (MCP, decided 2026-12-11). Assistants such as ChatGPT
    are third-party clients that identify themselves with a Client ID Metadata Document (CIMD): Auth0 must
    advertise CIMD, they may use only domain-level connections, and they need a default grant to the
    MCP API, or Auth0 refuses with "Client tpc_... is not authorized to access resource server".
    DCR (open registration) stays off.
#>
function Get-Auth0AssistantFindings([string]$SiteUrl, $Connections) {
    # Tenant switches, read from the tenant's public metadata. The Management API names for the CIMD
    # switches are not documented, so these are checked here and set by hand in Settings > Advanced.
    $meta = try { Invoke-RestMethod "https://$($script:Auth0.Domain)/.well-known/oauth-authorization-server" } catch { $null }
    $switches = [ordered]@{
        'client_id_metadata_document_supported'          = '"Client ID Metadata Document (CIMD) Registration" and "Dynamic CIMD Registration"'
        'authorization_response_iss_parameter_supported' = '"Include Issuer in Authorization Responses"'
    }
    foreach ($key in $switches.Keys) {
        $on = $meta -and $meta.PSObject.Properties[$key] -and [bool]$meta.$key
        if ($on) { New-Finding "Assistants: $key" 'ok' 'on' $null }
        else { New-Finding "Assistants: $key" 'different' "turn on $($switches[$key]) in Settings > Advanced (by hand)" $null }
    }
    if ($meta -and $meta.PSObject.Properties['registration_endpoint'] -and $meta.registration_endpoint) {
        New-Finding 'Assistants: open registration (DCR)' 'different' 'DCR is on; assistants use CIMD, so turn off "Dynamic Client Registration (DCR)" in Settings > Advanced (by hand)' $null
    }
    else { New-Finding 'Assistants: open registration (DCR)' 'ok' 'off' $null }

    # Third-party clients may use only domain-level connections: each sign-in method members use.
    foreach ($spec in $script:Auth0Connections | Where-Object Enabled) {
        $connection = $Connections | Where-Object name -EQ $spec.Name | Select-Object -First 1
        if (-not $connection) { continue }
        # is_domain_connection can't be picked with ?fields=, so the whole connection is read.
        $full = Invoke-Auth0 Get "connections/$($connection.id)"
        if ($full.PSObject.Properties['is_domain_connection'] -and $full.is_domain_connection) {
            New-Finding "Assistants: $($spec.Label)" 'ok' 'domain level' $null
        }
        else {
            New-Finding "Assistants: $($spec.Label)" 'different' 'not promoted to domain level, so an assistant cannot sign in with it' {
                param($f)
                Invoke-Auth0 Patch "connections/$($f.Data.Id)" @{ is_domain_connection = $true } | Out-Null
            } @{ Id = $connection.id }
        }
    }

    # Default permission for third-party apps on the MCP API: user-delegated access, no scopes needed.
    $identifier = "$SiteUrl/mcp"
    $grants = @(Invoke-Auth0 Get "client-grants?audience=$([uri]::EscapeDataString($identifier))&per_page=100") | ForEach-Object { $_ }
    $default = $grants | Where-Object { $_.PSObject.Properties['default_for'] -and $_.default_for -eq 'third_party_clients' } | Select-Object -First 1
    if ($default) {
        New-Finding 'Assistants: default permission' 'ok' "third-party apps may call $identifier for the signed-in member" $null
    }
    else {
        New-Finding 'Assistants: default permission' 'missing' "third-party apps have no access to $identifier" {
            param($f)
            Invoke-Auth0 Post 'client-grants' @{
                audience = $f.Data.Identifier; scope = @(); default_for = 'third_party_clients'; subject_type = 'user'
            } | Out-Null
        } @{ Identifier = $identifier }
    }
}

<#
.SYNOPSIS
    The API an AI assistant's MCP access tokens are issued for. Its identifier is the site's /mcp address,
    which main.bicep sets as Auth0__Audience on the web app. Created when missing; an existing one is
    left as it is (its identifier can't change), and nothing secret is read or written.
#>
function Get-Auth0McpApiFinding([string]$SiteUrl) {
    $identifier = "$SiteUrl/mcp"
    $apis = @(Invoke-Auth0 Get 'resource-servers?per_page=100') | ForEach-Object { $_ }
    if ($apis | Where-Object identifier -EQ $identifier) {
        return New-Finding 'MCP API' 'ok' $identifier $null
    }
    New-Finding 'MCP API' 'missing' "No API with identifier $identifier (AI assistants can't get tokens)." {
        param($f)
        Invoke-Auth0 Post 'resource-servers' @{
            name = $f.Data.Name; identifier = $f.Data.Identifier; signing_alg = 'RS256'
            # Long enough for an assistant session; the refresh token renews it.
            token_lifetime = 86400; allow_offline_access = $true; skip_consent_for_verifiable_first_party_clients = $true
        } | Out-Null
    } @{ Identifier = $identifier; Name = "Game Knights MCP ($(([uri]$SiteUrl).Host))" }
}

<#
.SYNOPSIS
    The sign-in page wears the club's theme: the theme the live site reports (/api/club/look), with
    the colours and logo from its theme.json beside app.css (themes/<theme>/theme.json, which keeps
    the same values as the theme's block in app.css). The logo is used only once the site serves it.
#>
function Get-Auth0BrandingFinding([string]$SiteUrl) {
    $look = try { Invoke-RestMethod "$SiteUrl/api/club/look" } catch { $null }
    if (-not $look) { return New-Finding 'Branding' 'unknown' "couldn't read the club's theme from $SiteUrl/api/club/look" $null }

    $themeFile = Join-Path $PSScriptRoot "../src/Hosts/GameKnights.Web/wwwroot/themes/$($look.theme)/theme.json"
    if (-not (Test-Path $themeFile)) { return New-Finding 'Branding' 'unknown' "no theme.json for the '$($look.theme)' theme" $null }
    $theme = Get-Content $themeFile -Raw | ConvertFrom-Json

    $want = @{ colors = @{ primary = $theme.primary; page_background = $theme.pageBackground } }
    $note = ''
    if ($theme.logo) {
        $logo = "$SiteUrl/_content/Web/themes/$($look.theme)/$($theme.logo)"
        $served = try { (Invoke-WebRequest $logo -Method Head -UseBasicParsing).StatusCode -eq 200 } catch { $false }
        if ($served) { $want.logo_url = $logo } else { $note = '; logo left out until the site serves it (deploy first)' }
    }

    $have = try { Invoke-Auth0 Get 'branding' } catch { $null }
    if (-not $have) {
        return New-Finding 'Branding' 'unknown' "couldn't read branding; the Management API application needs read:branding and update:branding$note" $null
    }

    $haveColors = $have.PSObject.Properties['colors']
    $same = $haveColors -and $haveColors.Value.primary -eq $want.colors.primary -and
        $haveColors.Value.page_background -eq $want.colors.page_background -and
        (-not $want.ContainsKey('logo_url') -or $have.PSObject.Properties['logo_url'] -and $have.logo_url -eq $want.logo_url)
    if ($same) { return New-Finding 'Branding' 'ok' "'$($look.theme)' theme$note" $null }

    New-Finding 'Branding' 'different' "sign-in page should use the '$($look.theme)' theme$note" {
        param($f)
        Invoke-Auth0 Patch 'branding' $f.Data.Want | Out-Null
    } @{ Want = $want }
}

function Get-Auth0ClientKeys {
    $secret = (Invoke-Auth0 Get "clients/$($script:Auth0.ClientId)?fields=client_id,client_secret&include_fields=true").client_secret
    @{ ClientId = $script:Auth0.ClientId; ClientSecret = $secret }
}
