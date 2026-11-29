@description('The name of the container app')
param containerAppName string

@description('The location')
param location string

@description('The tags')
param tags object

@description('The resource id of the container app environment')
param containerAppEnvId string

@description('The login server of the container registry')
param containerRegistryLoginServer string

@description('The resource id of the user-assigned identity that has AcrPull on the registry')
param identityId string

@description('Full image name. Để trống ở lần deploy đầu (chưa push image) → dùng image quickstart của Microsoft.')
param containerImage string = ''

@description('Port the app listens on inside the container (.NET 8+ image mặc định 8080)')
param targetPort int = 8080

@description('Số replica tối thiểu. 0 = scale-to-zero (không có request thì không tính tiền compute).')
@minValue(0)
param minReplicas int = 0

@description('Số replica tối đa')
@minValue(1)
param maxReplicas int = 1

@description('Plain (non-secret) environment variables: [{ name, value }]')
param envVars array = []

@description('Secrets: object { secretName: value }. Mỗi secret được map sang env var qua secretEnvVars.')
@secure()
param secrets object

@description('Map env var name → secret name: [{ name: \'ConnectionStrings__DefaultConnection\', secretRef: \'sql-connection-string\' }]')
param secretEnvVars array = []

@description('Custom domains đã gắn: [{ name: \'phongdirects.com\', certificateName: \'mc-...\' }]. certificateName là managed certificate trong environment.')
param customDomains array = []

var useQuickstart = empty(containerImage)
var image = useQuickstart ? 'mcr.microsoft.com/k8se/quickstart:latest' : containerImage
var port = useQuickstart ? 80 : targetPort

resource containerApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: containerAppName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppEnvId
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: port
        transport: 'auto'
        allowInsecure: false
        customDomains: [for d in customDomains: {
          name: d.name
          certificateId: '${containerAppEnvId}/managedCertificates/${d.certificateName}'
          bindingType: 'SniEnabled'
        }]
      }
      registries: [
        {
          server: containerRegistryLoginServer
          identity: identityId
        }
      ]
      secrets: [for s in items(secrets): {
        name: s.key
        value: s.value
      }]
    }
    template: {
      containers: [
        {
          name: 'portfolio'
          image: image
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: useQuickstart ? [] : concat(envVars, secretEnvVars)
        }
      ]
      scale: {
        minReplicas: minReplicas
        maxReplicas: maxReplicas
        rules: [
          {
            name: 'http-scale'
            http: {
              metadata: {
                concurrentRequests: '20'
              }
            }
          }
        ]
      }
    }
  }
}

@description('The container app name')
output name string = containerApp.name

@description('The public FQDN of the container app')
output fqdn string = containerApp.properties.configuration.ingress.fqdn
