using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Infrastructure;
using Portfolio_Phong.Models;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Controllers.Admin
{
    /// <summary>API quản trị thông tin cá nhân. Cần header X-Admin-Key.</summary>
    [ApiController]
    [Route("api/admin/profile")]
    [AdminApiKey]
    public class AdminProfileController : ControllerBase
    {
        private readonly IProfileService _profiles;

        public AdminProfileController(IProfileService profiles) => _profiles = profiles;

        [HttpGet]
        public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct)
            => Ok(await _profiles.GetAsync(ct));

        /// <summary>Tạo mới (lần đầu) hoặc cập nhật thông tin cơ bản.</summary>
        [HttpPut]
        public async Task<ActionResult<ProfileDto>> Upsert(UpdateProfileRequest request, CancellationToken ct)
            => Ok(await _profiles.UpsertAsync(request, ct));

        // ----- Skills -----

        /// <summary>Thay toàn bộ danh sách kỹ năng.</summary>
        [HttpPut("skills")]
        public async Task<ActionResult<ProfileDto>> SetSkills(UpdateSkillsRequest request, CancellationToken ct)
            => Ok(await _profiles.SetSkillsAsync(request.Skills, ct));

        [HttpPost("skills")]
        public async Task<ActionResult<ProfileDto>> AddSkill(AddSkillRequest request, CancellationToken ct)
            => Ok(await _profiles.AddSkillAsync(request.Skill, ct));

        [HttpDelete("skills/{skill}")]
        public async Task<ActionResult<ProfileDto>> RemoveSkill(string skill, CancellationToken ct)
            => Ok(await _profiles.RemoveSkillAsync(skill, ct));

        // ----- Social links -----

        [HttpPost("social-links")]
        public async Task<ActionResult<ProfileDto>> AddSocialLink(SocialLinkRequest request, CancellationToken ct)
            => Ok(await _profiles.AddSocialLinkAsync(request, ct));

        [HttpPut("social-links/{id:int}")]
        public async Task<ActionResult<ProfileDto>> UpdateSocialLink(int id, SocialLinkRequest request, CancellationToken ct)
            => Ok(await _profiles.UpdateSocialLinkAsync(id, request, ct));

        [HttpDelete("social-links/{id:int}")]
        public async Task<ActionResult<ProfileDto>> RemoveSocialLink(int id, CancellationToken ct)
            => Ok(await _profiles.RemoveSocialLinkAsync(id, ct));

        /// <summary>Sắp xếp lại link theo danh sách Id (kéo thả).</summary>
        [HttpPut("social-links/order")]
        public async Task<ActionResult<ProfileDto>> ReorderSocialLinks(ReorderRequest request, CancellationToken ct)
            => Ok(await _profiles.ReorderSocialLinksAsync(request.OrderedIds, ct));

        // ----- Ảnh avatar / cover -----

        /// <summary>Upload ảnh. kind = Avatar | Cover.</summary>
        [HttpPost("images/{kind}")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<ProfileDto>> UploadImage(ProfileImageKind kind, [FromForm] UploadFileForm form,
            CancellationToken ct)
        {
            await using var stream = form.File.OpenReadStream();
            return Ok(await _profiles.UploadImageAsync(kind, stream, form.File.FileName, form.File.ContentType,
                form.File.Length, ct));
        }

        [HttpDelete("images/{kind}")]
        public async Task<ActionResult<ProfileDto>> DeleteImage(ProfileImageKind kind, CancellationToken ct)
            => Ok(await _profiles.DeleteImageAsync(kind, ct));
    }
}
