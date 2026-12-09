using Portfolio_Phong.Dtos;

namespace Portfolio_Phong.Services.Interfaces
{
    /// <summary>
    /// Nghiệp vụ video.
    /// Lỗi được báo bằng exception: KeyNotFoundException (404), ArgumentException (400), InvalidOperationException (409).
    /// </summary>
    public interface IVideoService
    {
        // ----- Public -----
        Task<PagedResult<VideoDto>> SearchPublicAsync(VideoQuery query, CancellationToken ct = default);
        Task<VideoDto> GetPublicAsync(int id, CancellationToken ct = default);
        Task<List<string>> GetCategoriesAsync(CancellationToken ct = default);

        /// <summary>Toàn bộ video public, đủ chi tiết (URL video + ảnh phim) — dùng để dựng snapshot.json.</summary>
        Task<List<VideoDto>> GetAllPublicDetailedAsync(CancellationToken ct = default);
        Task IncrementViewAsync(int id, CancellationToken ct = default);

        // ----- Admin: truy vấn -----
        Task<PagedResult<AdminVideoDto>> SearchAdminAsync(AdminVideoQuery query, CancellationToken ct = default);
        Task<AdminVideoDto> GetAdminAsync(int id, CancellationToken ct = default);

        // ----- Admin: upload -----
        /// <summary>Tạo record (Pending) + trả về presigned URL để upload thẳng lên R2.</summary>
        Task<CreateVideoResponse> CreateAsync(CreateVideoRequest request, CancellationToken ct = default);

        /// <summary>Cấp lại URL upload (khi URL cũ hết hạn).</summary>
        Task<UploadUrlResponse> GetUploadUrlAsync(int id, CancellationToken ct = default);

        /// <summary>Xác nhận client đã upload thẳng lên R2 xong → Ready.</summary>
        Task<AdminVideoDto> ConfirmUploadAsync(int id, ConfirmUploadRequest request, CancellationToken ct = default);

        /// <summary>Upload file qua server (chỉ file nhỏ ≤ VideoUpload:MaxServerUploadSizeMB) → Ready.</summary>
        Task<AdminVideoDto> UploadViaServerAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, double? durationSeconds, CancellationToken ct = default);

        Task<AdminVideoDto> UploadThumbnailAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, CancellationToken ct = default);

        /// <summary>Thêm ảnh phim (still / hậu trường).</summary>
        Task<AdminVideoDto> AddImageAsync(int id, Stream content, string fileName, string? contentType,
            long sizeBytes, string? caption, CancellationToken ct = default);

        Task<AdminVideoDto> DeleteImageAsync(int id, int imageId, CancellationToken ct = default);

        /// <summary>Video Failed → Pending, cấp BlobName + URL upload mới.</summary>
        Task<CreateVideoResponse> ResetForReuploadAsync(int id, CancellationToken ct = default);

        /// <summary>Tạo lại bản preview nhẹ cho video nền (chạy nền bằng ffmpeg).</summary>
        Task<AdminVideoDto> RegeneratePreviewAsync(int id, CancellationToken ct = default);

        // ----- Admin: cập nhật / xoá -----
        Task<AdminVideoDto> UpdateAsync(int id, UpdateVideoRequest request, CancellationToken ct = default);
        Task<AdminVideoDto> SetFeaturedAsync(int id, bool isFeatured, CancellationToken ct = default);
        Task<AdminVideoDto> SoftDeleteAsync(int id, CancellationToken ct = default);
        Task<AdminVideoDto> RestoreAsync(int id, CancellationToken ct = default);

        /// <summary>Xoá vĩnh viễn record + file trên R2.</summary>
        Task DeletePermanentAsync(int id, CancellationToken ct = default);
    }
}
