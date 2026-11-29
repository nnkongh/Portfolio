// =============================================================================
//  Portfolio_Phong — hạ tầng Azure (scope: resource group)
//
//  Log Analytics ─► Container Apps Environment ─► Container App (min replica = 0)
//  Container Registry ◄─ AcrPull ─ User-assigned identity
//  Azure SQL (free offer, serverless, auto-pause)
//  Static Web App (giao diện public, app/web) ─► gọi API / đọc snapshot.json trên R2
// =============================================================================
targetScope = 'resourceGroup'

@description('Tên ứng dụng, dùng làm tiền tố cho tên tài nguyên')
@minLength(3)
@maxLength(12)
param appName string = 'portfolio'

@description('Môi trường')
@allowed([ 'dev', 'prod' ])
param environmentName string = 'prod'

@description('Region')
param location string = resourceGroup().location

@description('Tags áp cho mọi tài nguyên')
param tags object = {
  app: appName
  env: environmentName
  managedBy: 'bicep'
}

// ---------------------------- Container App ----------------------------------
@description('Image đầy đủ, ví dụ myacr.azurecr.io/portfolio:1.0.0. Bắt buộc — để trống sẽ báo lỗi (tránh vô tình quay về image Hello World).')
@minLength(1)
param containerImage string

@description('Số replica tối thiểu (0 = scale-to-zero)')
param minReplicas int = 0

@description('Số replica tối đa')
param maxReplicas int = 1

// ---------------------------- SQL --------------------------------------------
@description('Dùng Azure SQL free offer (true) hoặc gói Basic ~5 USD/tháng (false)')
param sqlUseFreeOffer bool = true

@description('SQL admin login')
param sqlAdminLogin string = 'portfolioadmin'

@secure()
@description('SQL admin password')
param sqlAdminPassword string

// ---------------------------- App settings -----------------------------------
@secure()
@description('Admin:ApiKey — khoá trang /admin và API /api/admin/*')
param adminApiKey string

@description('CloudflareR2:AccountId')
param r2AccountId string

@secure()
@description('CloudflareR2:AccessKey')
param r2AccessKey string

@secure()
@description('CloudflareR2:SecretKey')
param r2SecretKey string

@description('CloudflareR2:BucketName')
param r2BucketName string

@description('CloudflareR2:PublicBaseUrl')
param r2PublicBaseUrl string

@description('CloudflareR2:Endpoint')
param r2Endpoint string

@description('Custom domains đã gắn qua CLI/Portal (giữ lại khi deploy lại): [{ name, certificateName }]')
param customDomains array = []

@description('Cors:AllowedOrigins thêm ngoài domain của Static Web App (domain mặc định + swaCustomDomains đã tự được thêm)')
param corsAllowedOrigins array = []

// ---------------------------- Static Web App (giao diện) ---------------------
@description('Region của Static Web App (SWA chỉ có ở westus2, centralus, eastus2, westeurope, eastasia)')
@allowed([ 'westus2', 'centralus', 'eastus2', 'westeurope', 'eastasia' ])
param staticWebAppLocation string = 'eastasia'

@description('Gói Static Web App: Free hoặc Standard')
@allowed([ 'Free', 'Standard' ])
param staticWebAppSku string = 'Free'

@description('Custom domain của giao diện, chỉ thêm khi DNS đã trỏ xong: [{ name, validation: cname-delegation | dns-txt-token }]')
param swaCustomDomains array = []

// ---------------------------- Naming -----------------------------------------
var suffix = take(uniqueString(resourceGroup().id), 6)
var baseName = '${appName}-${environmentName}'

var logAnalyticsName = 'log-${baseName}'
var containerAppEnvName = 'cae-${baseName}'
var containerAppName = 'ca-${baseName}'
var containerRegistryName = toLower(replace('acr${appName}${environmentName}${suffix}', '-', ''))
var identityName = 'id-${baseName}'
var sqlServerName = toLower('sql-${baseName}-${suffix}')
var sqlDatabaseName = 'sqldb-${baseName}'
var staticWebAppName = 'swa-${baseName}'

// ---------------------------- Modules ----------------------------------------
module logAnalytics 'core/monitor/log-analytics.bicep' = {
  name: 'log-analytics'
  params: {
    logAnalyticsWorkspaceName: logAnalyticsName
    location: location
    tags: tags
  }
}

module containerAppEnv 'core/host/container-app-env.bicep' = {
  name: 'container-app-env'
  params: {
    containerAppEnvName: containerAppEnvName
    location: location
    tags: tags
    logAnalyticsName: logAnalytics.outputs.name
  }
}

module containerRegistry 'core/host/container-registry.bicep' = {
  name: 'container-registry'
  params: {
    containerRegistryName: containerRegistryName
    location: location
    tags: tags
  }
}

module registryAccess 'core/security/registry-access.bicep' = {
  name: 'registry-access'
  params: {
    identityName: identityName
    location: location
    tags: tags
    containerRegistryName: containerRegistry.outputs.name
  }
}

module sql 'core/database/sql-database.bicep' = {
  name: 'sql-database'
  params: {
    sqlServerName: sqlServerName
    databaseName: sqlDatabaseName
    location: location
    tags: tags
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    useFreeOffer: sqlUseFreeOffer
  }
}

// Connection Timeout=60: DB serverless đang pause cần ~30-60s để resume ở request đầu tiên.
var sqlConnectionString = 'Server=tcp:${sql.outputs.fullyQualifiedDomainName},1433;Initial Catalog=${sql.outputs.databaseName};User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;'

module staticWebApp 'core/host/static-web-app.bicep' = {
  name: 'static-web-app'
  params: {
    name: staticWebAppName
    location: staticWebAppLocation
    tags: tags
    sku: staticWebAppSku
    customDomains: swaCustomDomains
  }
}

// Giao diện chạy trên domain của SWA → backend phải cho phép CORS từ đó
var allCorsOrigins = union(
  [ 'https://${staticWebApp.outputs.defaultHostname}' ],
  map(swaCustomDomains, d => 'https://${d.name}'),
  corsAllowedOrigins)

// map() thay cho vòng for: danh sách phụ thuộc output của SWA nên chỉ biết được lúc deploy
var corsEnvVars = map(range(0, length(allCorsOrigins)), i => {
  name: 'Cors__AllowedOrigins__${i}'
  value: allCorsOrigins[i]
})

module containerApp 'core/host/container-app.bicep' = {
  name: 'container-app'
  params: {
    containerAppName: containerAppName
    location: location
    tags: tags
    containerAppEnvId: containerAppEnv.outputs.containerAppEnvId
    containerRegistryLoginServer: containerRegistry.outputs.loginServer
    identityId: registryAccess.outputs.id
    containerImage: containerImage
    minReplicas: minReplicas
    maxReplicas: maxReplicas
    customDomains: customDomains
    secrets: {
      'sql-connection-string': sqlConnectionString
      'admin-api-key': adminApiKey
      'r2-access-key': r2AccessKey
      'r2-secret-key': r2SecretKey
    }
    secretEnvVars: [
      { name: 'ConnectionStrings__DefaultConnection', secretRef: 'sql-connection-string' }
      { name: 'Admin__ApiKey', secretRef: 'admin-api-key' }
      { name: 'CloudflareR2__AccessKey', secretRef: 'r2-access-key' }
      { name: 'CloudflareR2__SecretKey', secretRef: 'r2-secret-key' }
    ]
    envVars: concat([
      { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
      { name: 'CloudflareR2__AccountId', value: r2AccountId }
      { name: 'CloudflareR2__BucketName', value: r2BucketName }
      { name: 'CloudflareR2__PublicBaseUrl', value: r2PublicBaseUrl }
      { name: 'CloudflareR2__Endpoint', value: r2Endpoint }
    ], corsEnvVars)
  }
}

// ---------------------------- Outputs ----------------------------------------
output containerRegistryLoginServer string = containerRegistry.outputs.loginServer
output containerAppName string = containerApp.outputs.name
output appUrl string = 'https://${containerApp.outputs.fqdn}'
output sqlServerFqdn string = sql.outputs.fullyQualifiedDomainName
output sqlDatabaseName string = sql.outputs.databaseName
output staticWebAppName string = staticWebApp.outputs.name
output staticWebAppUrl string = 'https://${staticWebApp.outputs.defaultHostname}'
