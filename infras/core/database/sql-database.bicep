@description('The name of the logical SQL server (globally unique, lowercase)')
param sqlServerName string

@description('The name of the database')
param databaseName string

@description('The location')
param location string

@description('The tags')
param tags object

@description('SQL administrator login')
param administratorLogin string

@secure()
@description('SQL administrator password')
param administratorLoginPassword string

@description('''
true  = Azure SQL Database free offer (serverless GP_S_Gen5_2, 100.000 vCore-seconds + 32 GB / tháng, 0đ).
        Khi hết hạn mức tháng → DB tự pause tới đầu tháng sau (không phát sinh tiền).
false = gói Basic (5 DTU, 2 GB) — rẻ nhất có trả phí (~5 USD/tháng), dùng khi subscription đã hết suất free.
''')
param useFreeOffer bool = true

@description('Số phút không hoạt động trước khi DB serverless tự pause (tối thiểu 15)')
@minValue(15)
param autoPauseDelayMinutes int = 15

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: sqlServerName
  location: location
  tags: tags
  properties: {
    administratorLogin: administratorLogin
    administratorLoginPassword: administratorLoginPassword
    version: '12.0'
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// Container Apps (Consumption) không có IP outbound cố định → cho phép các dịch vụ Azure truy cập.
resource allowAzureServices 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource database 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: databaseName
  location: location
  tags: tags
  sku: useFreeOffer
    ? {
        name: 'GP_S_Gen5'
        tier: 'GeneralPurpose'
        family: 'Gen5'
        capacity: 2
      }
    : {
        name: 'Basic'
        tier: 'Basic'
        capacity: 5
      }
  properties: useFreeOffer
    ? {
        collation: 'SQL_Latin1_General_CP1_CI_AS'
        useFreeLimit: true
        freeLimitExhaustionBehavior: 'AutoPause'
        autoPauseDelay: autoPauseDelayMinutes
        minCapacity: json('0.5')
        maxSizeBytes: 34359738368 // 32 GB
        zoneRedundant: false
        requestedBackupStorageRedundancy: 'Local'
      }
    : {
        collation: 'SQL_Latin1_General_CP1_CI_AS'
        maxSizeBytes: 2147483648 // 2 GB
        zoneRedundant: false
        requestedBackupStorageRedundancy: 'Local'
      }
}

@description('The fully qualified domain name of the SQL server')
output fullyQualifiedDomainName string = sqlServer.properties.fullyQualifiedDomainName

@description('The SQL server name')
output sqlServerName string = sqlServer.name

@description('The database name')
output databaseName string = database.name
