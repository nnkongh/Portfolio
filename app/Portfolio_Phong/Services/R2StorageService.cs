using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Portfolio_Phong.Options;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    /// <summary>Cloudflare R2 qua API tương thích S3.</summary>
    public sealed class R2StorageService : IStorageService, IDisposable
    {
        /// <summary>Giới hạn của chữ ký SigV4.</summary>
        private static readonly TimeSpan MaxPresignLifetime = TimeSpan.FromDays(7);

        private readonly AmazonS3Client _s3;
        private readonly string _bucket;
        private readonly string? _publicBaseUrl;

        public R2StorageService(IOptions<R2Options> options)
        {
            var o = options.Value;
            if (string.IsNullOrWhiteSpace(o.AccountId) || string.IsNullOrWhiteSpace(o.AccessKey)
                || string.IsNullOrWhiteSpace(o.SecretKey) || string.IsNullOrWhiteSpace(o.BucketName))
                throw new InvalidOperationException(
                    "Thiếu cấu hình CloudflareR2:AccountId / AccessKey / SecretKey / BucketName.");

            _bucket = o.BucketName;
            _publicBaseUrl = string.IsNullOrWhiteSpace(o.PublicBaseUrl) ? null : o.PublicBaseUrl.TrimEnd('/');

            _s3 = new AmazonS3Client(new BasicAWSCredentials(o.AccessKey, o.SecretKey), new AmazonS3Config
            {
                ServiceURL = $"https://{o.AccountId}.r2.cloudflarestorage.com",
                AuthenticationRegion = "auto",
                ForcePathStyle = true,
                // R2 không hỗ trợ đầy đủ checksum mặc định của AWSSDK v4
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            });
        }

        public async Task UploadAsync(string key, Stream content, string contentType, string? cacheControl = null,
            string? contentDisposition = null, CancellationToken ct = default)
        {
            var request = new PutObjectRequest
            {
                BucketName = _bucket,
                Key = key,
                InputStream = content,
                AutoCloseStream = false,
                ContentType = contentType,
                DisablePayloadSigning = true,   // R2 khuyến nghị
            };
            if (!string.IsNullOrEmpty(cacheControl)) request.Headers.CacheControl = cacheControl;
            if (!string.IsNullOrEmpty(contentDisposition)) request.Headers.ContentDisposition = contentDisposition;

            await _s3.PutObjectAsync(request, ct);
        }

        public async Task DeleteAsync(string? key, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(key)) return;
            await _s3.DeleteObjectAsync(_bucket, key, ct);   // S3/R2: xoá key không tồn tại vẫn thành công
        }

        public async Task DownloadToFileAsync(string key, string filePath, CancellationToken ct = default)
        {
            using var response = await _s3.GetObjectAsync(_bucket, key, ct);
            await response.WriteResponseStreamToFileAsync(filePath, false, ct);
        }

        public async Task<StoredObjectInfo?> GetInfoAsync(string key, CancellationToken ct = default)
        {
            try
            {
                var meta = await _s3.GetObjectMetadataAsync(_bucket, key, ct);
                return new StoredObjectInfo(meta.ContentLength, meta.Headers.ContentType);
            }
            catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        public Uri GetReadUrl(string key, TimeSpan validFor)
        {
            if (_publicBaseUrl is not null)
                return new Uri($"{_publicBaseUrl}/{string.Join('/', key.Split('/').Select(Uri.EscapeDataString))}");

            return Presign(key, HttpVerb.GET, null, validFor);
        }

        public Uri GetUploadUrl(string key, string contentType, TimeSpan validFor)
            => Presign(key, HttpVerb.PUT, contentType, validFor);

        private Uri Presign(string key, HttpVerb verb, string? contentType, TimeSpan validFor)
        {
            if (validFor > MaxPresignLifetime) validFor = MaxPresignLifetime;

            var request = new GetPreSignedUrlRequest
            {
                BucketName = _bucket,
                Key = key,
                Verb = verb,
                Expires = DateTime.UtcNow.Add(validFor),
                Protocol = Protocol.HTTPS,
            };
            if (contentType is not null) request.ContentType = contentType;

            return new Uri(_s3.GetPreSignedURL(request));
        }

        public void Dispose() => _s3.Dispose();
    }
}
