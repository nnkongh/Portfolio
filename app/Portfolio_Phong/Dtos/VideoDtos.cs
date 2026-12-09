using System.ComponentModel.DataAnnotations;
using Portfolio_Phong.Models;

namespace Portfolio_Phong.Dtos
{
    // =========================================================================
    //  QUERY
    // =========================================================================

    public class VideoQuery
    {
        public string? Keyword { get; set; }
        public string? Category { get; set; }
        public string? Tag { get; set; }
        public bool? Featured { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 12;
    }

    public class AdminVideoQuery : VideoQuery
    {
        public VideoStatus? Status { get; set; }
        public bool IncludeDeleted { get; set; }
    }

    // =========================================================================
    //  RESPONSE
    // =========================================================================

    /// <summary>Video trả ra trang public.</summary>
    public class VideoDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? Category { get; set; }
        public List<string> Tags { get; set; } = new();
        public string? Genre { get; set; }
        public string? ProductionPeriod { get; set; }
        public string? Credits { get; set; }
        public double? PreviewStartSeconds { get; set; }
        public string? ProjectType { get; set; }
        public string? Client { get; set; }

        /// <summary>Ảnh của phim. Chỉ có ở API chi tiết (/api/videos/{id}), danh sách trả về rỗng.</summary>
        public List<VideoImageDto> Images { get; set; } = new();
        public bool IsFeatured { get; set; }
        public int ViewCount { get; set; }
        public double? DurationSeconds { get; set; }
        public string DurationText { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public string SizeText { get; set; } = string.Empty;
        public Uri? ThumbnailUrl { get; set; }

        /// <summary>
        /// Bản preview nhẹ của đoạn chiếu thử (H.264 ≤1080p, không tiếng, dài ~15s, đã cắt sẵn từ PreviewStartSeconds
        /// → phát từ giây 0). Dùng cho video nền; null thì dùng VideoUrl như cũ.
        /// </summary>
        public Uri? PreviewUrl { get; set; }
        public string? YouTubeUrl { get; set; }

        /// <summary>Chỉ có ở API chi tiết (public URL hoặc presigned 1 giờ).</summary>
        public Uri? VideoUrl { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Video cho trang quản trị (thêm trạng thái, thông tin file).</summary>
    public class AdminVideoDto : VideoDto
    {
        public VideoStatus Status { get; set; }
        public string BlobName { get; set; } = string.Empty;
        public string? ThumbnailBlobName { get; set; }
        public PreviewStatus PreviewStatus { get; set; }
        public string? PreviewError { get; set; }
        public string? OriginalFileName { get; set; }
        public string? ContentType { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime? DeletedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class UploadUrlResponse
    {
        /// <summary>Presigned URL (PUT) để client upload thẳng lên Cloudflare R2.</summary>
        public Uri UploadUrl { get; set; } = default!;
        public DateTimeOffset ExpiresAt { get; set; }
        public string Method { get; set; } = "PUT";

        /// <summary>Header phải gửi kèm khi PUT (Content-Type đã được ký vào URL). Một lần PUT tối đa 5 GB.</summary>
        public Dictionary<string, string> RequiredHeaders { get; set; } = new();
    }

    public class CreateVideoResponse
    {
        public AdminVideoDto Video { get; set; } = default!;
        public UploadUrlResponse Upload { get; set; } = default!;

        /// <summary>true nếu file đủ nhỏ để upload qua server (POST /api/admin/videos/{id}/file).</summary>
        public bool CanUploadViaServer { get; set; }
    }

    // =========================================================================
    //  REQUEST
    // =========================================================================

    public class CreateVideoRequest
    {
        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        [MaxLength(100)]
        public string? Category { get; set; }

        public List<string>? Tags { get; set; }

        /// <summary>Thể loại phim, vd: "Drama, Short film".</summary>
        [MaxLength(200)]
        public string? Genre { get; set; }

        /// <summary>Thời gian thực hiện, vd: "03/2025 – 06/2025".</summary>
        [MaxLength(100)]
        public string? ProductionPeriod { get; set; }

        /// <summary>Ê-kíp, mỗi dòng một người.</summary>
        [MaxLength(2000)]
        public string? Credits { get; set; }

        /// <summary>Giây bắt đầu đoạn chiếu thử 15 giây. Để trống = từ đầu.</summary>
        [Range(0, 86399)]
        public double? PreviewStartSeconds { get; set; }

        /// <summary>Film, Music Video hoặc Commercial / Social Media (trang Editor).</summary>
        [MaxLength(50)]
        public string? ProjectType { get; set; }

        /// <summary>Đạo diễn hoặc nhãn hàng.</summary>
        [MaxLength(200)]
        public string? Client { get; set; }

        public bool IsFeatured { get; set; }

        [MaxLength(500)]
        public string? YouTubeUrl { get; set; }

        /// <summary>Tên file gốc (dùng để lấy đuôi file: .mp4, .mov...).</summary>
        [Required, MaxLength(255)]
        public string FileName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ContentType { get; set; }

        [Range(1, long.MaxValue)]
        public long SizeBytes { get; set; }
    }

    public class UpdateVideoRequest
    {
        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string? Description { get; set; }

        [MaxLength(100)]
        public string? Category { get; set; }

        public List<string>? Tags { get; set; }

        /// <summary>Thể loại phim, vd: "Drama, Short film".</summary>
        [MaxLength(200)]
        public string? Genre { get; set; }

        /// <summary>Thời gian thực hiện, vd: "03/2025 – 06/2025".</summary>
        [MaxLength(100)]
        public string? ProductionPeriod { get; set; }

        /// <summary>Ê-kíp, mỗi dòng một người.</summary>
        [MaxLength(2000)]
        public string? Credits { get; set; }

        /// <summary>Giây bắt đầu đoạn chiếu thử 15 giây. Để trống = từ đầu.</summary>
        [Range(0, 86399)]
        public double? PreviewStartSeconds { get; set; }

        /// <summary>Film, Music Video hoặc Commercial / Social Media (trang Editor).</summary>
        [MaxLength(50)]
        public string? ProjectType { get; set; }

        /// <summary>Đạo diễn hoặc nhãn hàng.</summary>
        [MaxLength(200)]
        public string? Client { get; set; }

        public bool IsFeatured { get; set; }

        /// <summary>Để trống sẽ xoá link YouTube hiện có.</summary>
        [MaxLength(500)]
        public string? YouTubeUrl { get; set; }
    }

    public class ConfirmUploadRequest
    {
        /// <summary>Thời lượng video (giây) — client đọc từ thẻ &lt;video&gt; trước khi upload.</summary>
        [Range(0, 86399)]
        public double? DurationSeconds { get; set; }
    }

    public class SetFeaturedRequest
    {
        public bool IsFeatured { get; set; }
    }

    public class VideoImageDto
    {
        public int Id { get; set; }
        public Uri Url { get; set; } = default!;
        public string? Caption { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class UploadVideoImageForm
    {
        [Required]
        public IFormFile File { get; set; } = default!;

        [MaxLength(200)]
        public string? Caption { get; set; }
    }

    public class UploadFileForm
    {
        [Required]
        public IFormFile File { get; set; } = default!;
    }

    public class UploadVideoFileForm : UploadFileForm
    {
        [Range(0, 86399)]
        public double? DurationSeconds { get; set; }
    }
}
