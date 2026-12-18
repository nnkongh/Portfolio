<#
.SYNOPSIS
  Build + push image backend mới lên GitHub Container Registry (ghcr.io), cập nhật Container App, rồi kiểm tra snapshot.json trên R2.

.DESCRIPTION
  Chạy từ máy có Docker + Azure CLI (đã `az login` và `docker login ghcr.io`). Đọc infras/.env:
    CONTAINER_IMAGE  image đang chạy, vd ghcr.io/nnkongh/portfolio-web:1.0.0 (lấy registry + repo từ đây;
                     chạy xong script tự ghi tag mới vào đây để lần deploy Bicep sau không quay về image cũ)
    ADMIN_API_KEY    dùng để gọi POST /api/admin/site/snapshot nếu snapshot chưa tự xuất hiện

  Giao diện public đã tách sang app/web (Static Web App). Cho tới khi SWA + domain chạy xong, script tạm
  gộp giao diện CŨ (file zip backup của wwwroot) vào image để phongdirects.com không bị mất trang.
  Khi phongdirects.com đã trỏ sang SWA thì chạy với -SkipLegacyFrontend.

  Không đụng tới database. Bản có tạo preview video (PreviewGenerator) cần 3 cột mới trong bảng Videos:
  chạy infras/migrate-AddVideoPreview.sql (hoặc bản -nogo trong Query editor của Azure Portal) lên
  Azure SQL TRƯỚC khi deploy image này. Chạy lại script nhiều lần cũng an toàn (idempotent).
  Sau khi deploy, backend tự tạo preview cho mọi video cũ (chạy nền, từng video một).

.EXAMPLE
  ./infras/scripts/deploy-backend.ps1
  ./infras/scripts/deploy-backend.ps1 -Tag 1.1.0 -SkipLegacyFrontend
#>
[CmdletBinding()]
param(
  [string]$ResourceGroup = 'rg-portfolio-prod',
  [string]$ContainerApp = 'ca-portfolio-prod',
  [string]$SiteUrl = 'https://api.phongdirects.com',
  [string]$Tag = (Get-Date -Format 'yyyyMMdd-HHmm'),
  [string]$LegacyFrontendZip,   # mặc định: <thư mục cha của repo>\Porfolio-wwwroot-backup-2026-11-28.zip
  [switch]$SkipLegacyFrontend,
  [switch]$Yes
)

$ErrorActionPreference = 'Stop'
# Windows PowerShell 5.1: $PSScriptRoot rỗng trong giá trị mặc định của param() → tính sau param
$scriptDir = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$repoRoot = (Resolve-Path (Join-Path $scriptDir '..\..')).Path
if (-not $LegacyFrontendZip) {
  $LegacyFrontendZip = Join-Path (Split-Path -Parent $repoRoot) 'Porfolio-wwwroot-backup-2026-11-28.zip'
}
$appDir = Join-Path $repoRoot 'app\Portfolio_Phong'
$envFile = Join-Path $repoRoot 'infras\.env'

function Write-Step([string]$text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

function Invoke-Native([string]$exe, [string[]]$arguments) {
  & $exe @arguments
  if ($LASTEXITCODE -ne 0) { throw "$exe $($arguments -join ' ') thất bại (exit $LASTEXITCODE)" }
}

function Read-DotEnv([string]$path) {
  $values = @{}
  foreach ($line in Get-Content -LiteralPath $path -Encoding UTF8) {
    if ($line -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)\s*$') {
      $values[$Matches[1]] = $Matches[2].Trim('"', "'")
    }
  }
  return $values
}

# ---------------------------------------------------------------------------
Write-Step 'Kiểm tra công cụ và cấu hình'
foreach ($tool in 'docker', 'az') {
  if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Chưa cài $tool." }
}
if (-not (Test-Path -LiteralPath $envFile)) { throw "Không thấy $envFile" }
$dotenv = Read-DotEnv $envFile

$currentImage = $dotenv['CONTAINER_IMAGE']
if ([string]::IsNullOrWhiteSpace($currentImage) -or $currentImage -notmatch '^([^/]+)/([^:]+)(:.+)?$') {
  throw 'CONTAINER_IMAGE trong infras/.env phải có dạng ghcr.io/<user>/<repo>:<tag>'
}
$registry = $Matches[1]
$repository = $Matches[2]
$newImage = "${registry}/${repository}:${Tag}"

$account = az account show --query '{sub:name, user:user.name}' -o tsv 2>$null
if ($LASTEXITCODE -ne 0) { throw 'Chưa đăng nhập Azure. Chạy: az login' }
Write-Host "Azure       : $account"
Write-Host "Container   : $ContainerApp ($ResourceGroup)"
Write-Host "Image cũ    : $currentImage"
Write-Host "Image mới   : $newImage"

# Snapshot cần URL public cố định của R2 → Container App phải có CloudflareR2__PublicBaseUrl
$publicBaseUrl = az containerapp show -g $ResourceGroup -n $ContainerApp `
  --query "properties.template.containers[0].env[?name=='CloudflareR2__PublicBaseUrl'].value | [0]" -o tsv
if ($LASTEXITCODE -ne 0) { throw "Không đọc được Container App $ContainerApp." }
if ([string]::IsNullOrWhiteSpace($publicBaseUrl)) {
  throw 'Container App chưa có biến CloudflareR2__PublicBaseUrl → backend sẽ tắt snapshot.json. Deploy lại Bicep trước.'
}
$snapshotUrl = $publicBaseUrl.TrimEnd('/') + '/site/snapshot.json'
Write-Host "Snapshot    : $snapshotUrl"

# ---------------------------------------------------------------------------
Write-Step 'Chuẩn bị build context'
$buildDir = Join-Path ([IO.Path]::GetTempPath()) "portfolio-build-$Tag"
if (Test-Path -LiteralPath $buildDir) { Remove-Item -LiteralPath $buildDir -Recurse -Force }
# robocopy: exit < 8 là thành công
robocopy $appDir $buildDir /E /NFL /NDL /NJH /NJS /NP /XD bin obj App_Data .vs /XF appsettings.Development.json *.user | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy thất bại (exit $LASTEXITCODE)" }

if ($SkipLegacyFrontend) {
  Write-Host 'Không gộp giao diện cũ: image chỉ có API + /admin.'
} else {
  $zip = (Resolve-Path -LiteralPath $LegacyFrontendZip -ErrorAction SilentlyContinue)
  if (-not $zip) { throw "Không thấy $LegacyFrontendZip. Truyền -LegacyFrontendZip hoặc -SkipLegacyFrontend." }
  $legacyDir = Join-Path $buildDir '_legacy'
  Expand-Archive -LiteralPath $zip.Path -DestinationPath $legacyDir -Force
  # Giữ admin MỚI của repo, chỉ lấy lại các trang public cũ
  Get-ChildItem -LiteralPath $legacyDir -Force | Where-Object { $_.Name -ne 'admin' } |
    Copy-Item -Destination (Join-Path $buildDir 'wwwroot') -Recurse -Force
  Remove-Item -LiteralPath $legacyDir -Recurse -Force
  Write-Host "Đã gộp giao diện cũ từ $($zip.Path) (tạm thời, tới khi chuyển domain sang SWA)."
}

# ---------------------------------------------------------------------------
Write-Step "Build image $newImage"
Invoke-Native 'docker' @('build', '--platform', 'linux/amd64', '-t', $newImage, $buildDir)

Write-Step "Push lên $registry"
# Cần `docker login ghcr.io` trước (PAT có quyền write:packages); thiếu thì push báo unauthorized
Invoke-Native 'docker' @('push', $newImage)
Write-Host 'Package trên GHCR phải ở chế độ Public thì Container App mới kéo được image (GitHub → Packages → portfolio-web → Package settings).' -ForegroundColor Yellow

# ---------------------------------------------------------------------------
if (-not $Yes) {
  $answer = Read-Host "`nCập nhật $ContainerApp sang $newImage ? (y/N)"
  if ($answer -notin @('y', 'Y')) { Write-Host 'Đã dừng. Image đã push nhưng Container App chưa đổi.'; exit 0 }
}

Write-Step 'Cập nhật Container App'
Invoke-Native 'az' @('containerapp', 'update', '-g', $ResourceGroup, '-n', $ContainerApp, '--image', $newImage, '-o', 'none')

# Ghi tag mới vào .env để `az deployment group create ... main.bicepparam` lần sau không quay về image cũ
$envText = Get-Content -LiteralPath $envFile -Raw -Encoding UTF8
$envText = [regex]::Replace($envText, '(?m)^CONTAINER_IMAGE=.*$', "CONTAINER_IMAGE=$newImage")
[IO.File]::WriteAllText($envFile, $envText, (New-Object Text.UTF8Encoding($false)))
Write-Host "Đã ghi CONTAINER_IMAGE=$newImage vào infras/.env"

# ---------------------------------------------------------------------------
Write-Step 'Chờ backend sẵn sàng (/health/ready — DB serverless có thể mất ~1 phút để thức)'
$ready = $false
for ($i = 1; $i -le 20 -and -not $ready; $i++) {
  try {
    $r = Invoke-WebRequest -Uri "$SiteUrl/health/ready" -UseBasicParsing -TimeoutSec 60
    $ready = $r.StatusCode -eq 200
  } catch { Start-Sleep -Seconds 10 }
}
if (-not $ready) { throw "Backend chưa sẵn sàng sau ~5 phút. Xem log: az containerapp logs show -g $ResourceGroup -n $ContainerApp --tail 100" }
Write-Host 'Backend OK.'

# ---------------------------------------------------------------------------
Write-Step 'Kiểm tra snapshot.json trên R2'
function Test-Snapshot {
  try {
    $r = Invoke-WebRequest -Uri $snapshotUrl -UseBasicParsing -TimeoutSec 30 -Headers @{ 'Cache-Control' = 'no-cache' }
    return $r.StatusCode -eq 200
  } catch { return $false }
}

# Backend tự dựng snapshot khi khởi động nếu chưa có → chờ một chút
$found = $false
for ($i = 1; $i -le 6 -and -not $found; $i++) { if (Test-Snapshot) { $found = $true } else { Start-Sleep -Seconds 5 } }

if (-not $found) {
  Write-Host 'Chưa thấy snapshot → gọi POST /api/admin/site/snapshot'
  $adminKey = $dotenv['ADMIN_API_KEY']
  if ([string]::IsNullOrWhiteSpace($adminKey)) { throw 'Thiếu ADMIN_API_KEY trong infras/.env' }
  $res = Invoke-RestMethod -Method Post -Uri "$SiteUrl/api/admin/site/snapshot" -Headers @{ 'X-Admin-Key' = $adminKey } -TimeoutSec 120
  Write-Host ("Đã dựng: {0} video, {1} dự án, lúc {2}" -f $res.videos, $res.upcoming, $res.generatedAt)
  $found = Test-Snapshot
}

if ($found) {
  Write-Host "`nXong. Snapshot: $snapshotUrl" -ForegroundColor Green
} else {
  throw "Vẫn không đọc được $snapshotUrl. Xem log: az containerapp logs show -g $ResourceGroup -n $ContainerApp --tail 100"
}
