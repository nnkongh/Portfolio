using System.ComponentModel.DataAnnotations;

namespace Portfolio_Phong.Dtos
{
    public class UpcomingProjectDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? ProjectType { get; set; }
        public string? Role { get; set; }
        public string? Expected { get; set; }
        public string? Description { get; set; }
        public string? Credits { get; set; }
        public Uri? CoverUrl { get; set; }

        /// <summary>Link xem / tải PDF (public URL hoặc presigned 1 giờ). Null nếu chưa có PDF.</summary>
        public Uri? PdfUrl { get; set; }
        public string? PdfFileName { get; set; }
        public string? PdfSizeText { get; set; }

        public int DisplayOrder { get; set; }
        public bool IsPublished { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class SaveUpcomingProjectRequest
    {
        [Required, MaxLength(300)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ProjectType { get; set; }

        [MaxLength(100)]
        public string? Role { get; set; }

        [MaxLength(100)]
        public string? Expected { get; set; }

        [MaxLength(4000)]
        public string? Description { get; set; }

        [MaxLength(2000)]
        public string? Credits { get; set; }

        public int DisplayOrder { get; set; }

        public bool IsPublished { get; set; } = true;
    }
}
