# Tách giao diện sang Azure Static Web Apps

```
Người xem ──► phongdirects.com (Static Web App, app/web)
                 │  đọc snapshot.json ─► media.phongdirects.com (R2)
                 │  fallback / lượt xem ─► api.phongdirects.com (Container App)
Admin ──────► api.phongdirects.com/admin (Container App, giữ nguyên AdminGate)
```

Làm lần lượt — site cũ vẫn chạy cho tới bước 4.

## 0. Deploy backend mới + bật CORS cho R2

- Backend (có snapshot.json, /health): `powershell -ExecutionPolicy Bypass -File infras\scripts\deploy-backend.ps1`.
  Script tạm gộp giao diện cũ vào image để phongdirects.com không mất trang; sau bước 4 thì chạy lại với `-SkipLegacyFrontend`.
- CORS R2: Cloudflare → R2 → `portfolio-phong` → Settings → CORS Policy → dán nội dung `infras/r2-cors.json`.
  Có domain mặc định của SWA (bước 1) thì thêm nó vào `AllowedOrigins`.

## 1. Tạo Static Web App

```bash
cd infras
# nạp biến môi trường từ infras/.env (CONTAINER_IMAGE, SQL_ADMIN_PASSWORD, ADMIN_API_KEY, R2_*)
az deployment group create -g rg-portfolio-prod -p main.bicepparam
```

Output `staticWebAppUrl` (dạng `https://xxx.azurestaticapps.net`) đã tự được thêm vào CORS của backend.

## 2. Gắn api.phongdirects.com cho backend

```bash
# DNS: CNAME api → ca-portfolio-prod.<env>.azurecontainerapps.io  (+ TXT asuid.api theo hướng dẫn của Azure)
az containerapp hostname add  -g rg-portfolio-prod -n ca-portfolio-prod --hostname api.phongdirects.com
az containerapp hostname bind -g rg-portfolio-prod -n ca-portfolio-prod --hostname api.phongdirects.com \
  --environment cae-portfolio-prod --validation-method CNAME
az containerapp hostname list -g rg-portfolio-prod -n ca-portfolio-prod -o table   # lấy certificateName
```

Kiểm tra `https://api.phongdirects.com/health` và `https://api.phongdirects.com/admin`.

## 3. Deploy giao diện lên SWA

GitHub → Settings → Secrets and variables → Actions:

| Loại | Tên | Giá trị |
|---|---|---|
| Secret | `AZURE_STATIC_WEB_APPS_API_TOKEN` | `az staticwebapp secrets list -n swa-portfolio-prod -g rg-portfolio-prod --query properties.apiKey -o tsv` |
| Variable | `PUBLIC_API_BASE` | `https://api.phongdirects.com` |
| Variable | `PUBLIC_SNAPSHOT_URL` | `https://media.phongdirects.com/site/snapshot.json` |

Chạy workflow **web** (`.github/workflows/web.yml`), mở `staticWebAppUrl` để kiểm tra.

R2 phải cho phép CORS `GET` từ domain giao diện (Cloudflare → R2 → bucket → Settings → CORS policy),
vì trang đọc `snapshot.json` bằng `fetch`:

```json
[{ "AllowedOrigins": ["https://phongdirects.com", "https://www.phongdirects.com", "https://<swa>.azurestaticapps.net"],
   "AllowedMethods": ["GET", "HEAD"], "AllowedHeaders": ["*"], "MaxAgeSeconds": 3600 }]
```

## 4. Chuyển phongdirects.com sang SWA

1. Gỡ domain khỏi Container App: `az containerapp hostname delete -g rg-portfolio-prod -n ca-portfolio-prod --hostname phongdirects.com`
2. Trong `main.bicepparam`: `customDomains` chỉ còn `api.phongdirects.com` (certificateName ở bước 2);
   thêm `{ name: 'phongdirects.com', validation: 'dns-txt-token' }` vào `swaCustomDomains`.
3. Deploy lại Bicep, lấy token: `az staticwebapp hostname show -n swa-portfolio-prod -g rg-portfolio-prod --hostname phongdirects.com --query validationToken`
4. DNS: thêm TXT với token đó, trỏ apex về SWA (ALIAS/ANAME hoặc CNAME flattening — Cloudflare hỗ trợ CNAME ở apex).

## Chạy local

```bash
cd app/Portfolio_Phong && dotnet run      # backend http://localhost:5229 (admin: /admin)
cd app/web && npm install && npm run dev  # giao diện http://localhost:4321, tự proxy /api và /_storage
```
