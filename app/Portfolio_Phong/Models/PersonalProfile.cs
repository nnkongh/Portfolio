using System.ComponentModel.DataAnnotations;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Models
{
    public class PersonalProfile
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Title { get; set; }          // vd: Video Editor

        [MaxLength(2000)]
        public string? Bio { get; set; }

        [EmailAddress, MaxLength(200)]
        public string? Email { get; set; }

        [Phone, MaxLength(50)]
        public string? Phone { get; set; }

        /// <summary>Admin bật/tắt: có hiện email trên trang public không.</summary>
        public bool ShowEmail { get; set; } = true;

        /// <summary>Admin bật/tắt: có hiện số điện thoại trên trang public không (mặc định ẩn).</summary>
        public bool ShowPhone { get; set; }

        [MaxLength(500)]
        public string? AvatarBlobName { get; set; }

        [MaxLength(500)]
        public string? CoverBlobName { get; set; }

        public List<string> Skills { get; set; } = new();
        public List<SocialLink> SocialLinks { get; set; } = new();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // =====================================================================
        //  CẤU HÌNH
        // =====================================================================

        public const long MaxAvatarSizeBytes = 5L * 1024 * 1024;    // 5 MB
        public const long MaxCoverSizeBytes = 10L * 1024 * 1024;    // 10 MB
        public const int MaxSkills = 50;
        public const int MaxSkillLength = 50;

        public static readonly IReadOnlyDictionary<string, string> AllowedImageTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".png"] = "image/png",
                [".webp"] = "image/webp",
                [".gif"] = "image/gif",
            };

        // =====================================================================
        //  TẠO / CẬP NHẬT / VALIDATE
        // =====================================================================

        /// <summary>Tạo profile mới. Ném ArgumentException nếu dữ liệu không hợp lệ.</summary>
        public static PersonalProfile Create(string fullName, string? title = null, string? bio = null,
            string? email = null, string? phone = null)
        {
            var profile = new PersonalProfile { CreatedAt = DateTime.UtcNow };
            ApplyInfo(profile, fullName, title, bio, email, phone);
            return profile;
        }

        /// <summary>Cập nhật thông tin cơ bản. Ném ArgumentException nếu dữ liệu không hợp lệ.</summary>
        public static void UpdateInfo(PersonalProfile profile, string fullName, string? title, string? bio,
            string? email, string? phone)
        {
            ApplyInfo(profile, fullName, title, bio, email, phone);
            Touch(profile);
        }

        /// <summary>Validate toàn bộ profile, trả về danh sách lỗi (rỗng nếu hợp lệ).</summary>
        public static List<string> Validate(PersonalProfile profile)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(profile, new ValidationContext(profile), results, validateAllProperties: true);
            var errors = results.Select(r => r.ErrorMessage ?? "Dữ liệu không hợp lệ.").ToList();

            if (profile.Skills.Count > MaxSkills)
                errors.Add($"Tối đa {MaxSkills} kỹ năng.");

            foreach (var link in profile.SocialLinks.Where(l => !SocialLink.IsValidUrl(l.Url)))
                errors.Add($"Link {link.Platform} không hợp lệ: {link.Url}");

            return errors;
        }

        public static bool IsValidEmail(string? email)
            => !string.IsNullOrWhiteSpace(email) && new EmailAddressAttribute().IsValid(email.Trim());

        /// <summary>Chuẩn hoá số điện thoại: giữ lại chữ số và dấu + ở đầu. Null nếu không hợp lệ.</summary>
        public static string? NormalizePhone(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return null;
            var trimmed = phone.Trim();
            var digits = new string(trimmed.Where(char.IsDigit).ToArray());
            if (digits.Length < 8 || digits.Length > 15) return null;
            return trimmed.StartsWith('+') ? "+" + digits : digits;
        }

        public static void Touch(PersonalProfile profile) => profile.UpdatedAt = DateTime.UtcNow;

        /// <summary>Đặt hiển thị email / số điện thoại trên trang public (null = giữ nguyên).</summary>
        public static void SetContactVisibility(PersonalProfile profile, bool? showEmail, bool? showPhone)
        {
            if (showEmail.HasValue) profile.ShowEmail = showEmail.Value;
            if (showPhone.HasValue) profile.ShowPhone = showPhone.Value;
        }

        /// <summary>
        /// Tạo bản sao để trả ra trang public: ẩn Email / Phone theo lựa chọn của admin, chỉ giữ link đã sắp xếp.
        /// </summary>
        public static PersonalProfile ToPublic(PersonalProfile profile)
            => new()
            {
                Id = profile.Id,
                FullName = profile.FullName,
                Title = profile.Title,
                Bio = profile.Bio,
                Email = profile.ShowEmail ? profile.Email : null,
                Phone = profile.ShowPhone ? profile.Phone : null,
                ShowEmail = profile.ShowEmail,
                ShowPhone = profile.ShowPhone,
                AvatarBlobName = profile.AvatarBlobName,
                CoverBlobName = profile.CoverBlobName,
                Skills = profile.Skills.ToList(),
                SocialLinks = SocialLink.Sort(profile.SocialLinks),
                CreatedAt = profile.CreatedAt,
                UpdatedAt = profile.UpdatedAt,
            };

        /// <summary>Chữ cái viết tắt để làm avatar mặc định (vd: "Nguyễn Văn Phong" → "NP").</summary>
        public static string GetInitials(string? fullName)
        {
            var parts = (fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length switch
            {
                0 => "?",
                1 => parts[0][..1].ToUpperInvariant(),
                _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant(),
            };
        }

        // =====================================================================
        //  SKILLS
        // =====================================================================

        /// <summary>Chuẩn hoá danh sách kỹ năng: trim, bỏ rỗng, bỏ trùng (không phân biệt hoa thường), giới hạn số lượng.</summary>
        public static List<string> NormalizeSkills(IEnumerable<string?> skills)
            => skills.Select(s => s?.Trim())
                     .Where(s => !string.IsNullOrEmpty(s))
                     .Select(s => s!.Length > MaxSkillLength ? s[..MaxSkillLength] : s)
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .Take(MaxSkills)
                     .ToList();

        public static void SetSkills(PersonalProfile profile, IEnumerable<string?> skills)
        {
            profile.Skills = NormalizeSkills(skills);
            Touch(profile);
        }

        /// <summary>Thêm kỹ năng. Trả về false nếu đã tồn tại / rỗng / vượt giới hạn.</summary>
        public static bool AddSkill(PersonalProfile profile, string skill)
        {
            skill = skill?.Trim() ?? "";
            if (skill.Length == 0 || skill.Length > MaxSkillLength) return false;
            if (profile.Skills.Count >= MaxSkills) return false;
            if (profile.Skills.Contains(skill, StringComparer.OrdinalIgnoreCase)) return false;

            profile.Skills.Add(skill);
            Touch(profile);
            return true;
        }

        public static bool RemoveSkill(PersonalProfile profile, string skill)
        {
            var removed = profile.Skills.RemoveAll(s => s.Equals(skill?.Trim(), StringComparison.OrdinalIgnoreCase)) > 0;
            if (removed) Touch(profile);
            return removed;
        }

        // =====================================================================
        //  SOCIAL LINKS
        // =====================================================================

        /// <summary>Thêm link mạng xã hội (tự nhận diện nền tảng, tự đặt thứ tự cuối). Trùng URL sẽ ném lỗi.</summary>
        public static SocialLink AddSocialLink(PersonalProfile profile, string url, string? platform = null, string? icon = null)
        {
            var link = SocialLink.Create(profile.Id, url, platform, icon, SocialLink.NextDisplayOrder(profile.SocialLinks));

            if (profile.SocialLinks.Any(l => string.Equals(l.Url, link.Url, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Link này đã tồn tại.");

            profile.SocialLinks.Add(link);
            Touch(profile);
            return link;
        }

        public static bool RemoveSocialLink(PersonalProfile profile, int socialLinkId)
        {
            var link = profile.SocialLinks.FirstOrDefault(l => l.Id == socialLinkId);
            if (link is null) return false;

            profile.SocialLinks.Remove(link);
            SocialLink.NormalizeOrder(profile.SocialLinks);
            Touch(profile);
            return true;
        }

        public static void ReorderSocialLinks(PersonalProfile profile, IReadOnlyList<int> orderedIds)
        {
            SocialLink.Reorder(profile.SocialLinks, orderedIds);
            Touch(profile);
        }

        // =====================================================================
        //  ẢNH AVATAR / COVER (AZURE BLOB STORAGE)
        // =====================================================================

        /// <summary>Kiểm tra file ảnh avatar/cover trước khi upload.</summary>
        public static bool ValidateImageFile(ProfileImageKind kind, string fileName, string? contentType, long sizeBytes,
            out string? error)
        {
            var maxSize = kind == ProfileImageKind.Avatar ? MaxAvatarSizeBytes : MaxCoverSizeBytes;
            error = null;

            if (string.IsNullOrWhiteSpace(fileName))
                error = "Tên file không hợp lệ.";
            else if (!AllowedImageTypes.ContainsKey(Path.GetExtension(fileName)))
                error = $"Chỉ chấp nhận các định dạng: {string.Join(", ", AllowedImageTypes.Keys)}.";
            else if (!string.IsNullOrWhiteSpace(contentType)
                     && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                     && !contentType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase))
                error = $"Content type '{contentType}' không hợp lệ.";
            else if (sizeBytes <= 0)
                error = "File rỗng.";
            else if (sizeBytes > maxSize)
                error = $"Ảnh vượt quá dung lượng cho phép ({Video.FormatSize(maxSize)}).";

            return error is null;
        }

        public static string? GetImageBlobName(PersonalProfile profile, ProfileImageKind kind)
            => kind == ProfileImageKind.Avatar ? profile.AvatarBlobName : profile.CoverBlobName;

        /// <summary>
        /// Upload ảnh avatar/cover lên R2, gán BlobName mới vào profile và xoá ảnh cũ.
        /// Trả về BlobName mới.
        /// </summary>
        public static async Task<string> UploadImageAsync(IStorageService storage, PersonalProfile profile,
            ProfileImageKind kind, Stream content, string fileName, string? contentType, long sizeBytes,
            CancellationToken ct = default)
        {
            if (!ValidateImageFile(kind, fileName, contentType, sizeBytes, out var error))
                throw new ArgumentException(error, nameof(fileName));

            var ext = Path.GetExtension(fileName);
            var prefix = kind == ProfileImageKind.Avatar ? "profile/avatars" : "profile/covers";
            var newBlobName = Video.GenerateBlobName(prefix, ext);

            // Tên file luôn mới nên cache lâu được
            await storage.UploadAsync(newBlobName, content, AllowedImageTypes[ext], Video.ImmutableCacheControl, ct: ct);

            var oldBlobName = GetImageBlobName(profile, kind);
            SetImageBlobName(profile, kind, newBlobName);
            Touch(profile);

            await storage.DeleteAsync(oldBlobName, ct);

            return newBlobName;
        }

        /// <summary>Xoá ảnh avatar/cover trên R2 và gỡ khỏi profile.</summary>
        public static async Task<bool> DeleteImageAsync(IStorageService storage, PersonalProfile profile,
            ProfileImageKind kind, CancellationToken ct = default)
        {
            var blobName = GetImageBlobName(profile, kind);
            if (string.IsNullOrEmpty(blobName)) return false;

            await storage.DeleteAsync(blobName, ct);
            SetImageBlobName(profile, kind, null);
            Touch(profile);
            return true;
        }

        /// <summary>URL xem ảnh (public URL hoặc presigned, mặc định 24 giờ). Null nếu chưa có ảnh.</summary>
        public static Uri? GetImageUri(IStorageService storage, PersonalProfile profile,
            ProfileImageKind kind, TimeSpan? validFor = null)
        {
            var blobName = GetImageBlobName(profile, kind);
            return string.IsNullOrEmpty(blobName)
                ? null
                : storage.GetReadUrl(blobName, validFor ?? TimeSpan.FromHours(24));
        }

        // =====================================================================
        //  PRIVATE
        // =====================================================================

        private static void ApplyInfo(PersonalProfile profile, string fullName, string? title, string? bio,
            string? email, string? phone)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                throw new ArgumentException("Họ tên không được để trống.", nameof(fullName));
            if (!string.IsNullOrWhiteSpace(email) && !IsValidEmail(email))
                throw new ArgumentException("Email không hợp lệ.", nameof(email));

            string? normalizedPhone = null;
            if (!string.IsNullOrWhiteSpace(phone))
                normalizedPhone = NormalizePhone(phone) ?? throw new ArgumentException("Số điện thoại không hợp lệ.", nameof(phone));

            profile.FullName = fullName.Trim();
            profile.Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
            profile.Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
            profile.Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
            profile.Phone = normalizedPhone;
        }

        private static void SetImageBlobName(PersonalProfile profile, ProfileImageKind kind, string? blobName)
        {
            if (kind == ProfileImageKind.Avatar) profile.AvatarBlobName = blobName;
            else profile.CoverBlobName = blobName;
        }
    }

    public enum ProfileImageKind
    {
        Avatar = 0,
        Cover = 1
    }
}
