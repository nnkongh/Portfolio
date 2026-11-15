@description('The name of the user-assigned managed identity used by the container app to pull images')
param identityName string

@description('The location of the identity')
param location string

@description('The tags that will be applied to the identity')
param tags object

@description('The name of the existing container registry (same resource group)')
param containerRegistryName string

// Built-in role: AcrPull
var acrPullRoleId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'

resource containerRegistry 'Microsoft.ContainerRegistry/registries@2023-07-01' existing = {
  name: containerRegistryName
}

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: identityName
  location: location
  tags: tags
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(containerRegistry.id, identity.id, acrPullRoleId)
  scope: containerRegistry
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

@description('The resource id of the identity')
output id string = identity.id

@description('The principal id of the identity')
output principalId string = identity.properties.principalId
