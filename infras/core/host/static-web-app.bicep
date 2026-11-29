// Azure Static Web Apps — chứa giao diện public (app/web, Astro build ra HTML tĩnh).
// Code được đẩy lên bằng deployment token (GitHub Actions / SWA CLI), không gắn repo ở đây.

@description('Tên Static Web App')
param name string

@description('Region. SWA chỉ có ở: westus2, centralus, eastus2, westeurope, eastasia')
@allowed([ 'westus2', 'centralus', 'eastus2', 'westeurope', 'eastasia' ])
param location string

param tags object

@description('Free: 0 USD, đủ cho site tĩnh. Standard: ~9 USD/tháng (SLA, linked backend, private endpoint).')
@allowed([ 'Free', 'Standard' ])
param sku string = 'Free'

@description('''
Custom domain đã trỏ DNS xong: [{ name: 'phongdirects.com', validation: 'dns-txt-token' }, { name: 'www.phongdirects.com', validation: 'cname-delegation' }].
- Subdomain (www): tạo CNAME → defaultHostname trước, rồi deploy với validation 'cname-delegation'.
- Apex (phongdirects.com): deploy với 'dns-txt-token', lấy token bằng
  az staticwebapp hostname show -n <swa> -g <rg> --hostname phongdirects.com --query validationToken
  rồi thêm bản ghi TXT + ALIAS/ANAME (hoặc CNAME flattening) theo hướng dẫn của nhà cung cấp DNS.
''')
param customDomains array = []

resource swa 'Microsoft.Web/staticSites@2023-12-01' = {
  name: name
  location: location
  tags: tags
  sku: {
    name: sku
    tier: sku
  }
  properties: {
    // Build trên CI rồi đẩy thư mục dist lên → không cần Azure tự build
    provider: 'None'
    allowConfigFileUpdates: true
    stagingEnvironmentPolicy: 'Enabled'
  }
}

resource domains 'Microsoft.Web/staticSites/customDomains@2023-12-01' = [for d in customDomains: {
  parent: swa
  name: d.name
  properties: {
    validationMethod: d.?validation ?? 'cname-delegation'
  }
}]

output name string = swa.name
output defaultHostname string = swa.properties.defaultHostname
