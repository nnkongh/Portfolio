using Portfolio_Phong.Dtos;
using Portfolio_Phong.Models;

namespace Portfolio_Phong.Services.Interfaces
{
    /// <summary>
    /// Nghiệp vụ thông tin cá nhân (portfolio 1 người → chỉ có 1 profile).
    /// Lỗi được báo bằng exception: KeyNotFoundException (404), ArgumentException (400), InvalidOperationException (409).
    /// </summary>
    public interface IProfileService
    {
        /// <summary>Profile cho trang public (ẩn phone/email theo lựa chọn ShowPhone/ShowEmail của admin).</summary>
        Task<ProfileDto> GetPublicAsync(CancellationToken ct = default);

        /// <summary>Profile đầy đủ cho trang quản trị.</summary>
        Task<ProfileDto> GetAsync(CancellationToken ct = default);

        /// <summary>Tạo mới nếu chưa có, ngược lại cập nhật.</summary>
        Task<ProfileDto> UpsertAsync(UpdateProfileRequest request, CancellationToken ct = default);

        // ----- Skills -----
        Task<ProfileDto> SetSkillsAsync(IEnumerable<string> skills, CancellationToken ct = default);
        Task<ProfileDto> AddSkillAsync(string skill, CancellationToken ct = default);
        Task<ProfileDto> RemoveSkillAsync(string skill, CancellationToken ct = default);

        // ----- Social links -----
        Task<ProfileDto> AddSocialLinkAsync(SocialLinkRequest request, CancellationToken ct = default);
        Task<ProfileDto> UpdateSocialLinkAsync(int socialLinkId, SocialLinkRequest request, CancellationToken ct = default);
        Task<ProfileDto> RemoveSocialLinkAsync(int socialLinkId, CancellationToken ct = default);
        Task<ProfileDto> ReorderSocialLinksAsync(IReadOnlyList<int> orderedIds, CancellationToken ct = default);

        // ----- Ảnh avatar / cover -----
        Task<ProfileDto> UploadImageAsync(ProfileImageKind kind, Stream content, string fileName, string? contentType,
            long sizeBytes, CancellationToken ct = default);
        Task<ProfileDto> DeleteImageAsync(ProfileImageKind kind, CancellationToken ct = default);
    }
}
