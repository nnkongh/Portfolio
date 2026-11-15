using 'main.bicep'

param appName = 'portfolio'
param environmentName = 'prod'

// Lần đầu để trống; sau khi push image thì điền, ví dụ: '<acr>.azurecr.io/portfolio:1.0.0'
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

param corsAllowedOrigins = []
