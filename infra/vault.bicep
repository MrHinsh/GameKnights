// Step 1 of setting up an environment: the Key Vault, so its keys can be asked for and stored
// before anything else is created (Setup-Environment.ps1).
targetScope = 'resourceGroup'

@description('Deployment name, e.g. myclub.')
@minLength(3)
@maxLength(20)
param name string

param location string = resourceGroup().location

@description('The vault\'s name, from the environment settings; unique across Azure, 3-24 characters.')
@minLength(3)
@maxLength(24)
param vaultName string

@description('Object id of whoever runs the setup; may read and write the vault\'s secrets.')
param deployerPrincipalId string

@allowed(['User', 'ServicePrincipal'])
param deployerPrincipalType string = 'User'


resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: vaultName
  location: location
  tags: { app: 'board-game-club', deployment: name }
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 30
  }
}

var keyVaultSecretsOfficer = 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'

resource deployerWritesSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, deployerPrincipalId, keyVaultSecretsOfficer)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsOfficer)
    principalId: deployerPrincipalId
    principalType: deployerPrincipalType
  }
}

output vaultName string = vault.name
