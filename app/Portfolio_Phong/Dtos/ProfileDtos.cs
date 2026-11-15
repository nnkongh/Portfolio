using System.ComponentModel.DataAnnotations;

namespace Portfolio_Phong.Dtos
{
    // =========================================================================
    //  RESPONSE
    // =========================================================================

    public class ProfileDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Initials { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Bio { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public bool ShowEmail { get; set; }
        public bool ShowPhone { get; set; }
        public Uri? AvatarUrl { get; set; }
        public Uri? CoverUrl { get; set; }
        public List<string> Skills { get; set; } = new();
        public List<SocialLinkDto> SocialLinks { get; set; } = new();
        public DateTime? UpdatedAt { get; set; }
    }

    public class SocialLinkDto
    {
        public int Id { get; set; }
        public string Platform { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string? Icon { get; set; }
        public int DisplayOrder { get; set; }
    }

    // =========================================================================
    //  REQUEST
    // =========================================================================

    public class UpdateProfileRequest
    {
        [Required, MaxLength(200)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Title { get; set; }

        [MaxLength(2000)]
        public string? Bio { get; set; }

        [MaxLength(200)]
        public string? Email { get; set; }

        [MaxLength(50)]
        public string? Phone { get; set; }

        /// <summary>Hiện email trên trang public. Bỏ trống = giữ nguyên.</summary>
        public bool? ShowEmail { get; set; }

        /// <summary>Hiện số điện thoại trên trang public. Bỏ trống = giữ nguyên.</summary>
        public bool? ShowPhone { get; set; }
    }

    public class UpdateSkillsRequest
    {
        public List<string> Skills { get; set; } = new();
    }

    public class AddSkillRequest
    {
        [Required, MaxLength(50)]
        public string Skill { get; set; } = string.Empty;
    }

    public class SocialLinkRequest
    {
        [Required, MaxLength(500)]
        public string Url { get; set; } = string.Empty;

        /// <summary>Bỏ trống để tự nhận diện từ URL.</summary>
        [MaxLength(100)]
        public string? Platform { get; set; }

        [MaxLength(50)]
        public string? Icon { get; set; }
    }

    public class ReorderRequest
    {
        [Required]
        public List<int> OrderedIds { get; set; } = new();
    }
}
