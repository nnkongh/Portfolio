using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.StaticFiles;
using Portfolio_Phong.Models;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    /// <summary>
    /// CHỈ DÙNG KHI DEV (chưa cấu hình CloudflareR2): lưu file vào thư mục App_Data/storage trên máy.
    /// File được phục vụ tại /_storage/{key}; upload trực tiếp bằng PUT tới URL có chữ ký HMAC
    /// (giống presigned URL của R2) nên trang admin chạy y hệt khi dùng R2.
    /// </summary>
    public sealed class LocalStorageService : IStorageService
    {
        public const string RequestPath = "/_storage";

        private static readonly FileExtensionContentTypeProvider ContentTypes = new();

        private readonly string _root;
        private readonly byte[] _signingKey = RandomNumberGenerator.GetBytes(32);   // đổi mỗi lần chạy app

        public LocalStorageService(IWebHostEnvironment env)
        {
            _root = Path.GetFullPath(Path.Combine(env.ContentRootPath, "App_Data", "storage"));
            Directory.CreateDirectory(_root);
        }

        public string RootPath => _root;

        public async Task UploadAsync(string key, Stream content, string contentType, string? cacheControl = null,
            string? contentDisposition = null, CancellationToken ct = default)
        {
            var path = ResolvePath(key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var file = File.Create(path);
            await content.CopyToAsync(file, ct);
        }

        public Task DeleteAsync(string? key, CancellationToken ct = default)
        {
            if (!string.IsNullOrEmpty(key))
            {
                var path = ResolvePath(key);
                if (File.Exists(path)) File.Delete(path);
            }
            return Task.CompletedTask;
        }

        public async Task DownloadToFileAsync(string key, string filePath, CancellationToken ct = default)
        {
            await using var source = File.OpenRead(ResolvePath(key));
            await using var target = File.Create(filePath);
            await source.CopyToAsync(target, ct);
        }

        public Task<StoredObjectInfo?> GetInfoAsync(string key, CancellationToken ct = default)
        {
            var file = new FileInfo(ResolvePath(key));
            if (!file.Exists) return Task.FromResult<StoredObjectInfo?>(null);

            ContentTypes.TryGetContentType(file.Name, out var type);
            return Task.FromResult<StoredObjectInfo?>(new StoredObjectInfo(file.Length, type));
        }

        public Uri GetReadUrl(string key, TimeSpan validFor)
            => new($"{RequestPath}/{ValidateKey(key)}", UriKind.Relative);

        public Uri GetUploadUrl(string key, string contentType, TimeSpan validFor)
        {
            var exp = DateTimeOffset.UtcNow.Add(validFor).ToUnixTimeSeconds();
            var sig = Sign(ValidateKey(key), exp, contentType);
            return new Uri($"{RequestPath}/{key}?exp={exp}&sig={sig}", UriKind.Relative);
        }

        /// <summary>Đăng ký endpoint GET (file tĩnh, hỗ trợ Range để tua video) và PUT (upload có chữ ký).</summary>
        public static void MapEndpoints(WebApplication app, LocalStorageService storage)
        {
            app.MapMethods(RequestPath + "/{**key}", new[] { HttpMethods.Get, HttpMethods.Head }, (string key) =>
            {
                string path;
                try { path = storage.ResolvePath(key); }
                catch (ArgumentException) { return Results.NotFound(); }
                if (!File.Exists(path)) return Results.NotFound();

                if (!ContentTypes.TryGetContentType(path, out var type)) type = "application/octet-stream";
                return Results.File(path, type, enableRangeProcessing: true);   // Range → tua video được
            });

            app.MapPut(RequestPath + "/{**key}", async (HttpContext ctx, string key, long exp, string sig) =>
            {
                var contentType = ctx.Request.ContentType ?? "application/octet-stream";
                if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp
                    || !CryptographicOperations.FixedTimeEquals(
                        Encoding.ASCII.GetBytes(storage.Sign(key, exp, contentType)), Encoding.ASCII.GetBytes(sig)))
                    return Results.StatusCode(StatusCodes.Status403Forbidden);

                // Cho phép body lớn bằng giới hạn video (mặc định Kestrel chặn ở giới hạn upload qua server)
                var sizeFeature = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = Video.MaxVideoSizeBytes;

                await storage.UploadAsync(key, ctx.Request.Body, contentType, ct: ctx.RequestAborted);
                return Results.Ok();
            });
        }

        private string Sign(string key, long exp, string contentType)
        {
            var data = Encoding.UTF8.GetBytes($"{key}\n{exp.ToString(CultureInfo.InvariantCulture)}\n{contentType}");
            return Convert.ToHexString(HMACSHA256.HashData(_signingKey, data));
        }

        private string ResolvePath(string key)
        {
            var path = Path.GetFullPath(Path.Combine(_root, ValidateKey(key)));
            if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Key không hợp lệ.", nameof(key));
            return path;
        }

        private static string ValidateKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Contains("..") || key.Contains('\\') || key.StartsWith('/'))
                throw new ArgumentException("Key không hợp lệ.", nameof(key));
            return key;
        }
    }
}
