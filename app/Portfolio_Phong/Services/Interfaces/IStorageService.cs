namespace Portfolio_Phong.Services.Interfaces
{
    /// <summary>Lưu trữ file (Cloudflare R2). Mọi file nằm trong 1 bucket, phân loại theo prefix của key.</summary>
    public interface IStorageService
    {
        /// <summary>Upload file qua server.</summary>
        Task UploadAsync(string key, Stream content, string contentType, string? cacheControl = null,
            string? contentDisposition = null, CancellationToken ct = default);

        /// <summary>Xoá file, bỏ qua nếu key rỗng hoặc file không tồn tại.</summary>
        Task DeleteAsync(string? key, CancellationToken ct = default);

        /// <summary>Tải file về ổ đĩa (dùng khi xử lý ở server, vd tạo preview bằng ffmpeg).</summary>
        Task DownloadToFileAsync(string key, string filePath, CancellationToken ct = default);

        /// <summary>Thông tin file, null nếu không tồn tại.</summary>
        Task<StoredObjectInfo?> GetInfoAsync(string key, CancellationToken ct = default);

        /// <summary>URL xem file: public URL nếu có cấu hình PublicBaseUrl, ngược lại là presigned GET.</summary>
        Uri GetReadUrl(string key, TimeSpan validFor);

        /// <summary>Presigned PUT để client upload thẳng lên R2. Client phải gửi đúng header Content-Type.</summary>
        Uri GetUploadUrl(string key, string contentType, TimeSpan validFor);
    }

    public record StoredObjectInfo(long SizeBytes, string? ContentType);
}
