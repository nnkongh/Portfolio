using 'main.bicep'

param appName = 'portfolio'
param environmentName = 'prod'

// Bắt buộc, ví dụ: '<acr>.azurecr.io/portfolio:1.0.0' (đặt trong infras/.env)
param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')

param minReplicas = 0
param maxReplicas = 1

param sqlUseFreeOffer = true
param sqlAdminLogin = 'portfolioadmin'

// ---- Secrets: đọc từ biến môi trường, KHÔNG ghi thẳng vào file ----
param sqlAdminPassword = readEnvironmentVariable('SQL_ADMIN_PASSWORD')
param adminApiKey = readEnvironmentVariable('ADMIN_API_KEY')
param r2AccessKey = readEnvironmentVariable('R2_ACCESS_KEY')
param r2SecretKey = readEnvironmentVariable('R2_SECRET_KEY')

// ---- Cloudflare R2 (không bí mật) ----
param r2AccountId = '1e3e5f0240890cc960a87adce0ec9e31'
param r2BucketName = 'portfolio-phong'
param r2PublicBaseUrl = 'https://media.phongdirects.com'
param r2Endpoint = 'https://1e3e5f0240890cc960a87adce0ec9e31.r2.cloudflarestorage.com/portfolio-phong'

// Domain của Static Web App (mặc định + swaCustomDomains) đã tự được thêm vào CORS
param corsAllowedOrigins = []

// ---- Static Web App (giao diện public, app/web) ----
param staticWebAppLocation = 'eastasia'
param staticWebAppSku = 'Free'

// Chỉ thêm SAU KHI đã trỏ DNS về SWA (xem infras/README-swa.md), vd:
//   { name: 'phongdirects.com', validation: 'dns-txt-token' }
//   { name: 'www.phongdirects.com', validation: 'cname-delegation' }
param swaCustomDomains = []

// Domain gắn vào Container App (backend) + managed certificate
// (xem: az containerapp hostname list -g rg-portfolio-prod -n ca-portfolio-prod -o table).
// Khi chuyển phongdirects.com sang SWA: thay dòng này bằng api.phongdirects.com (xem infras/README-swa.md).
param customDomains = [
  {
    name: 'phongdirects.com'
    certificateName: 'mc-cae-portfolio--phongdirects-com-9651'
  }
]
