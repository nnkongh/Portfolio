using Microsoft.EntityFrameworkCore;
using Portfolio_Phong.Data;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Models;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Services
{
    public class ProfileService : IProfileService
    {
        private readonly AppDbContext _db;
        private readonly IStorageService _storage;

        public ProfileService(AppDbContext db, IStorageService storage)
        {
            _db = db;
            _storage = storage;
        }

        public async Task<ProfileDto> GetPublicAsync(CancellationToken ct = default)
        {
            var profile = await Query().AsNoTracking().FirstOrDefaultAsync(ct) ?? throw NotFound();
            return await MapAsync(PersonalProfile.ToPublic(profile), ct);
        }

        public async Task<ProfileDto> GetAsync(CancellationToken ct = default)
            => await MapAsync(await Query().AsNoTracking().FirstOrDefaultAsync(ct) ?? throw NotFound(), ct);

        public async Task<ProfileDto> UpsertAsync(UpdateProfileRequest request, CancellationToken ct = default)
        {
            var profile = await Query().FirstOrDefaultAsync(ct);
            if (profile is null)
            {
                profile = PersonalProfile.Create(request.FullName, request.Title, request.Bio, request.Email, request.Phone);
                _db.PersonalProfiles.Add(profile);
            }
            else
            {
                PersonalProfile.UpdateInfo(profile, request.FullName, request.Title, request.Bio, request.Email, request.Phone);
            }
            PersonalProfile.SetContactVisibility(profile, request.ShowEmail, request.ShowPhone);

            await _db.SaveChangesAsync(ct);
            return await MapAsync(profile, ct);
        }

        // ----- Skills -----

        public Task<ProfileDto> SetSkillsAsync(IEnumerable<string> skills, CancellationToken ct = default)
            => ModifyAsync(p => PersonalProfile.SetSkills(p, skills), ct);

        public Task<ProfileDto> AddSkillAsync(string skill, CancellationToken ct = default)
            => ModifyAsync(p =>
            {
                if (!PersonalProfile.AddSkill(p, skill))
                    throw new InvalidOperationException(
                        $"Không thể thêm kỹ năng: rỗng, đã tồn tại hoặc vượt quá {PersonalProfile.MaxSkills} kỹ năng.");
            }, ct);

        public Task<ProfileDto> RemoveSkillAsync(string skill, CancellationToken ct = default)
            => ModifyAsync(p =>
            {
                if (!PersonalProfile.RemoveSkill(p, skill))
                    throw new KeyNotFoundException($"Không có kỹ năng '{skill}'.");
            }, ct);

        // ----- Social links -----

        public Task<ProfileDto> AddSocialLinkAsync(SocialLinkRequest request, CancellationToken ct = default)
            => ModifyAsync(p => PersonalProfile.AddSocialLink(p, request.Url, request.Platform, request.Icon), ct);

        public Task<ProfileDto> UpdateSocialLinkAsync(int socialLinkId, SocialLinkRequest request, CancellationToken ct = default)
            => ModifyAsync(p =>
            {
                var link = p.SocialLinks.FirstOrDefault(l => l.Id == socialLinkId) ?? throw LinkNotFound(socialLinkId);

                var normalizedUrl = SocialLink.NormalizeUrl(request.Url);
                if (normalizedUrl is not null && p.SocialLinks.Any(l => l.Id != socialLinkId
                        && string.Equals(l.Url, normalizedUrl, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Link này đã tồn tại.");

                SocialLink.Update(link, request.Url, request.Platform, request.Icon);
                PersonalProfile.Touch(p);
            }, ct);

        public Task<ProfileDto> RemoveSocialLinkAsync(int socialLinkId, CancellationToken ct = default)
            => ModifyAsync(p =>
            {
                if (!PersonalProfile.RemoveSocialLink(p, socialLinkId)) throw LinkNotFound(socialLinkId);
            }, ct);

        public Task<ProfileDto> ReorderSocialLinksAsync(IReadOnlyList<int> orderedIds, CancellationToken ct = default)
            => ModifyAsync(p => PersonalProfile.ReorderSocialLinks(p, orderedIds), ct);

        // ----- Ảnh -----

        public async Task<ProfileDto> UploadImageAsync(ProfileImageKind kind, Stream content, string fileName,
            string? contentType, long sizeBytes, CancellationToken ct = default)
        {
            var profile = await LoadAsync(ct);
            await PersonalProfile.UploadImageAsync(_storage, profile, kind, content, fileName, contentType, sizeBytes, ct);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(profile, ct);
        }

        public async Task<ProfileDto> DeleteImageAsync(ProfileImageKind kind, CancellationToken ct = default)
        {
            var profile = await LoadAsync(ct);
            if (!await PersonalProfile.DeleteImageAsync(_storage, profile, kind, ct))
                throw new KeyNotFoundException(kind == ProfileImageKind.Avatar ? "Chưa có ảnh đại diện." : "Chưa có ảnh bìa.");

            await _db.SaveChangesAsync(ct);
            return await MapAsync(profile, ct);
        }

        // =====================================================================
        //  PRIVATE
        // =====================================================================

        private IQueryable<PersonalProfile> Query()
            => _db.PersonalProfiles.Include(p => p.SocialLinks).OrderBy(p => p.Id);

        private async Task<PersonalProfile> LoadAsync(CancellationToken ct)
            => await Query().FirstOrDefaultAsync(ct) ?? throw NotFound();

        private async Task<ProfileDto> ModifyAsync(Action<PersonalProfile> action, CancellationToken ct)
        {
            var profile = await LoadAsync(ct);
            action(profile);
            await _db.SaveChangesAsync(ct);
            return await MapAsync(profile, ct);
        }

        private static KeyNotFoundException NotFound()
            => new("Chưa có thông tin cá nhân. Hãy tạo bằng PUT /api/admin/profile.");

        private static KeyNotFoundException LinkNotFound(int id) => new($"Không tìm thấy link #{id}.");

        private async Task<ProfileDto> MapAsync(PersonalProfile p, CancellationToken ct)
            => new()
            {
                Id = p.Id,
                FullName = p.FullName,
                Initials = PersonalProfile.GetInitials(p.FullName),
                Title = p.Title,
                Bio = p.Bio,
                Email = p.Email,
                Phone = p.Phone,
                ShowEmail = p.ShowEmail,
                ShowPhone = p.ShowPhone,
                AvatarUrl = PersonalProfile.GetImageUri(_storage, p, ProfileImageKind.Avatar),
                CoverUrl = PersonalProfile.GetImageUri(_storage, p, ProfileImageKind.Cover),
                Skills = p.Skills.ToList(),
                SocialLinks = SocialLink.Sort(p.SocialLinks).Select(l => new SocialLinkDto
                {
                    Id = l.Id,
                    Platform = l.Platform,
                    Url = l.Url,
                    Icon = l.Icon,
                    DisplayOrder = l.DisplayOrder,
                }).ToList(),
                UpdatedAt = p.UpdatedAt,
            };
    }
}
