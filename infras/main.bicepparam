using 'main.bicep'

param appName = 'portfolio'
param environmentName = 'prod'

// Bắt buộc, ví dụ: 'ghcr.io/nnkongh/portfolio-web:1.0.0' (đặt trong infras/.env)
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

// Apex xác minh bằng TXT (xem infras/README-swa.md). www: Cloudflare tự chuyển hướng về apex nên không gắn.
param swaCustomDomains = [
  { name: 'phongdirects.com', validation: 'dns-txt-token' }
]

// Domain gắn vào Container App (backend) + managed certificate
// (xem: az containerapp hostname list -g rg-portfolio-prod -n ca-portfolio-prod -o table).
// phongdirects.com đã chuyển sang Static Web App → backend chỉ còn api.phongdirects.com.
param customDomains = [
  {
    name: 'api.phongdirects.com'
    certificateName: 'mc-cae-portfolio--api-phongdirects-1063'
  }
]
