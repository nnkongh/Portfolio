using System.ComponentModel.DataAnnotations;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Models
{
    /// <summary>Dự án sắp ra mắt — trang Coming Soon (ảnh bìa + thông tin + file PDF).</summary>
    public class UpcomingProject
    {
        public int Id { get; set; }

        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;

        /// <summary>Loại dự án, vd: "Phim ngắn", "Music video".</summary>
        [MaxLength(100)]
        public string? ProjectType { get; set; }

        /// <summary>Vai trò của mình trong dự án, vd: "Director".</summary>
        [MaxLength(100)]
        public string? Role { get; set; }

        /// <summary>Thời gian dự kiến, vd: "Dự kiến Q2/2027".</summary>
        [MaxLength(100)]
        public string? Expected { get; set; }

        [MaxLength(4000)]
        public string? Description { get; set; }

        /// <summary>Ê-kíp, mỗi dòng một người, vd: "Quay phim: Trần B".</summary>
        [MaxLength(2000)]
        public string? Credits { get; set; }

        [MaxLength(500)]
        public string? CoverBlobName { get; set; }

        [MaxLength(500)]
        public string? PdfBlobName { get; set; }

        [MaxLength(255)]
        public string? PdfFileName { get; set; }

        public long PdfSizeBytes { get; set; }

        public int DisplayOrder { get; set; }

        /// <summary>Tắt để ẩn khỏi trang public mà không cần xoá.</summary>
        public bool IsPublished { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // =====================================================================
        //  CẤU HÌNH
        // =====================================================================

        public const long MaxPdfSizeBytes = 50L * 1024 * 1024;   // 50 MB

        // =====================================================================
        //  TẠO / CẬP NHẬT
        // =====================================================================

        public static UpcomingProject Create(string title, string? projectType, string? role, string? expected,
            string? description, string? credits, int displayOrder, bool isPublished)
        {
            var p = new UpcomingProject { CreatedAt = DateTime.UtcNow };
            Apply(p, title, projectType, role, expected, description, credits, displayOrder, isPublished);
            p.UpdatedAt = null;
            return p;
        }

        public static void Update(UpcomingProject p, string title, string? projectType, string? role, string? expected,
            string? description, string? credits, int displayOrder, bool isPublished)
            => Apply(p, title, projectType, role, expected, description, credits, displayOrder, isPublished);

        private static void Apply(UpcomingProject p, string title, string? projectType, string? role, string? expected,
            string? description, string? credits, int displayOrder, bool isPublished)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Tên dự án không được để trống.", nameof(title));

            p.Title = title.Trim();
            p.ProjectType = NullIfEmpty(projectType);
            p.Role = NullIfEmpty(role);
            p.Expected = NullIfEmpty(expected);
            p.Description = NullIfEmpty(description);
            p.Credits = NullIfEmpty(credits);
            p.DisplayOrder = displayOrder;
            p.IsPublished = isPublished;
            p.UpdatedAt = DateTime.UtcNow;
        }

        // =====================================================================
        //  TRUY VẤN
        // =====================================================================

        public static IOrderedQueryable<UpcomingProject> OrderForDisplay(IQueryable<UpcomingProject> source)
            => source.OrderBy(p => p.DisplayOrder).ThenByDescending(p => p.CreatedAt);

        // =====================================================================
        //  LƯU TRỮ (CLOUDFLARE R2)
        // =====================================================================

        /// <summary>Upload ảnh bìa (JPG/PNG/WebP, giới hạn như ảnh bìa video), xoá ảnh cũ.</summary>
        public static async Task UploadCoverAsync(IStorageService storage, UpcomingProject p, Stream content,
            string fileName, string? contentType, long sizeBytes, CancellationToken ct = default)
        {
            if (!Video.ValidateThumbnailFile(fileName, contentType, sizeBytes, out var error))
                throw new ArgumentException(error, nameof(fileName));

            var ext = Path.GetExtension(fileName);
            var blobName = Video.GenerateBlobName("upcoming/covers", ext);
            await storage.UploadAsync(blobName, content, Video.AllowedThumbnailTypes[ext], Video.ImmutableCacheControl, ct: ct);

            var old = p.CoverBlobName;
            p.CoverBlobName = blobName;
            p.UpdatedAt = DateTime.UtcNow;
            await storage.DeleteAsync(old, ct);
        }

        /// <summary>Upload file PDF (tối đa 50 MB), xoá file cũ.</summary>
        public static async Task UploadPdfAsync(IStorageService storage, UpcomingProject p, Stream content,
            string fileName, long sizeBytes, CancellationToken ct = default)
        {
            if (!string.Equals(Path.GetExtension(fileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Chỉ nhận file PDF.", nameof(fileName));
            if (sizeBytes <= 0)
                throw new ArgumentException("File PDF trống.", nameof(fileName));
            if (sizeBytes > MaxPdfSizeBytes)
                throw new ArgumentException($"File PDF không được lớn hơn {Video.FormatSize(MaxPdfSizeBytes)}.", nameof(fileName));

            var blobName = Video.GenerateBlobName("upcoming/pdfs", ".pdf");
            // "inline": mở xem ngay trên trình duyệt
            await storage.UploadAsync(blobName, content, "application/pdf", Video.ImmutableCacheControl, "inline", ct);

            var old = p.PdfBlobName;
            p.PdfBlobName = blobName;
            p.PdfFileName = Path.GetFileName(fileName);
            p.PdfSizeBytes = sizeBytes;
            p.UpdatedAt = DateTime.UtcNow;
            await storage.DeleteAsync(old, ct);
        }

        public static async Task DeletePdfAsync(IStorageService storage, UpcomingProject p, CancellationToken ct = default)
        {
            var old = p.PdfBlobName;
            p.PdfBlobName = null;
            p.PdfFileName = null;
            p.PdfSizeBytes = 0;
            p.UpdatedAt = DateTime.UtcNow;
            await storage.DeleteAsync(old, ct);
        }

        public static async Task DeleteFilesAsync(IStorageService storage, UpcomingProject p, CancellationToken ct = default)
        {
            await storage.DeleteAsync(p.CoverBlobName, ct);
            await storage.DeleteAsync(p.PdfBlobName, ct);
        }

        /// <summary>URL xem file (public URL hoặc presigned 1 giờ). Null nếu chưa có file.</summary>
        public static Uri? GetReadUri(IStorageService storage, string? blobName)
            => string.IsNullOrEmpty(blobName) ? null : storage.GetReadUrl(blobName, TimeSpan.FromHours(1));

        private static string? NullIfEmpty(string? value)
            => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
