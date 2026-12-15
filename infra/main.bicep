// One club's Azure environment: the single source of truth for Azure (Aspire is local only).
// Step 3 of Setup-Environment.ps1, after vault.bicep and the keys; each club has its own infra/environments/<name>.json.
targetScope = 'resourceGroup'

@description('Deployment name; every resource name derives from it, e.g. myclub.')
@minLength(3)
@maxLength(20)
param name string

@description('Azure region.')
param location string = resourceGroup().location

@description('Optional custom domain, e.g. club.example.org. Empty uses the azurewebsites.net address.')
param customDomain string = ''

@description('The Key Vault from vault.bicep, already holding the keys.')
param vaultName string

@description('Test sites only (FR-038d): the vault holds Seed--TestAccounts, the testers\' account links.')
param testAccounts bool = false

@description('Test sites only: the vault holds Seed--BggUsernames, the scenario people\'s BGG usernames.')
param testBggUsernames bool = false


var compact = toLower(replace(name, '-', ''))
var suffix = uniqueString(resourceGroup().id)
var siteHost = empty(customDomain) ? '${name}.azurewebsites.net' : customDomain
var tags = { app: 'board-game-club', deployment: name }

// Logs and errors.
resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${name}-logs'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${name}-insights'
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

// Secrets, created first by vault.bicep.
resource vault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: vaultName
}

// The club's backups (T195): copies of the club's database in the backups container, written by the site's identity.
resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: take('${compact}st${suffix}', 24)
  location: location
  tags: tags
  kind: 'StorageV2'
  sku: { name: 'Standard_LRS' }
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    supportsHttpsTrafficOnly: true
  }
}

resource blobs 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource backups 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobs
  name: 'backups'
}

// The web app: pages, API, SignalR and workers in one always-on host (decided 2026-12-08).
resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: '${name}-plan'
  location: location
  tags: tags
  kind: 'linux'
  sku: { name: 'B1', tier: 'Basic' }
  properties: { reserved: true }
}

var secretRef = 'https://${vault.name}${environment().suffixes.keyvaultDns}/secrets'

resource site 'Microsoft.Web/sites@2023-12-01' = {
  name: name
  location: location
  tags: tags
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    keyVaultReferenceIdentity: 'SystemAssigned'
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      appCommandLine: 'dotnet GameKnights.Host.dll'
      alwaysOn: true
      webSocketsEnabled: true
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      healthCheckPath: '/health'
      appSettings: concat([
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
        { name: 'Site__BaseUrl', value: 'https://${siteHost}' }
        { name: 'Auth__UseDevelopmentSignIn', value: 'false' }
        { name: 'Auth0__Domain', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Auth0--Domain)' }
        { name: 'Auth0__ClientId', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Auth0--ClientId)' }
        { name: 'Auth0__ClientSecret', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Auth0--ClientSecret)' }
        // The Auth0 API the MCP server's access tokens are issued for (Setup-Environment.ps1 registers it).
        { name: 'Auth0__Audience', value: 'https://${siteHost}/mcp' }
        { name: 'Organiser__SetupToken', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Organiser--SetupToken)' }
        { name: 'Bgg__UseRecordedStub', value: 'false' }
        { name: 'Bgg__Token', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Bgg--Token)' }
        // Browser notifications (board 19): the VAPID pair Setup-Environment.ps1 makes once.
        { name: 'WebPush__PublicKey', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/WebPush--PublicKey)' }
        { name: 'WebPush__PrivateKey', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/WebPush--PrivateKey)' }
        { name: 'Storage__BlobEndpoint', value: storage.properties.primaryEndpoints.blob }
        // The club's database: one SQLite file in the site's persistent home folder.
        { name: 'WEBSITES_ENABLE_APP_SERVICE_STORAGE', value: 'true' }
        { name: 'Database__Sqlite', value: 'Data Source=/home/data/club.db' }
        { name: 'Database__SqliteJournal', value: 'DELETE' }
        { name: 'Database__BackupContainer', value: 'backups' }
      ], testAccounts ? [
        // Test sites only: applied at start-up to the imported club, adding only what is missing.
        { name: 'Seed__TestAccounts', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Seed--TestAccounts)' }
      ] : [], testBggUsernames ? [
        { name: 'Seed__BggUsernames', value: '@Microsoft.KeyVault(SecretUri=${secretRef}/Seed--BggUsernames)' }
      ] : [])
    }
  }
}

// The site's own logs: what the app writes to the console, its application logs and every HTTP request,
// written to files on the site and sent to the workspace above (AppServiceConsoleLogs, AppServiceAppLogs,
// AppServiceHTTPLogs).
resource siteLogs 'Microsoft.Web/sites/config@2023-12-01' = {
  parent: site
  name: 'logs'
  properties: {
    applicationLogs: { fileSystem: { level: 'Information' } }
    httpLogs: { fileSystem: { enabled: true, retentionInDays: 3, retentionInMb: 35 } }
    detailedErrorMessages: { enabled: true }
    failedRequestsTracing: { enabled: false }
  }
}

resource siteDiagnostics 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  scope: site
  name: 'to-${logs.name}'
  properties: {
    workspaceId: logs.id
    logs: [
      { category: 'AppServiceConsoleLogs', enabled: true }
      { category: 'AppServiceAppLogs', enabled: true }
      { category: 'AppServiceHTTPLogs', enabled: true }
    ]
  }
}

// Built-in role ids.
var keyVaultSecretsUser = '4633458b-17de-408a-b874-0445c86b69e6'

resource siteReadsSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, site.id, keyVaultSecretsUser)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUser)
    principalId: site.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

// The site writes, lists, reads and removes backups in the backups container with its own identity (T195); no keys.
var storageBlobDataContributor = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'

resource siteWritesBackups 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: backups
  name: guid(backups.id, site.id, storageBlobDataContributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributor)
    principalId: site.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

output siteName string = site.name
output siteUrl string = 'https://${siteHost}'

