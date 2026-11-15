using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Infrastructure;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Controllers.Admin
{
    /// <summary>API quản trị dự án sắp ra mắt (Coming Soon). Cần header X-Admin-Key.</summary>
    [ApiController]
    [Route("api/admin/upcoming")]
    [AdminApiKey]
    public class AdminUpcomingController : ControllerBase
    {
        private readonly IUpcomingService _upcoming;

        public AdminUpcomingController(IUpcomingService upcoming) => _upcoming = upcoming;

        [HttpGet]
        public async Task<ActionResult<List<UpcomingProjectDto>>> GetAll(CancellationToken ct)
            => Ok(await _upcoming.GetAllAsync(ct));

        [HttpPost]
        public async Task<ActionResult<UpcomingProjectDto>> Create(SaveUpcomingProjectRequest request, CancellationToken ct)
            => Ok(await _upcoming.CreateAsync(request, ct));

        [HttpPut("{id:int}")]
        public async Task<ActionResult<UpcomingProjectDto>> Update(int id, SaveUpcomingProjectRequest request, CancellationToken ct)
            => Ok(await _upcoming.UpdateAsync(id, request, ct));

        /// <summary>Xoá dự án + ảnh bìa + PDF trên R2. Không khôi phục được.</summary>
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            await _upcoming.DeleteAsync(id, ct);
            return NoContent();
        }

        [HttpPost("{id:int}/cover")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<UpcomingProjectDto>> UploadCover(int id, [FromForm] UploadFileForm form, CancellationToken ct)
        {
            await using var stream = form.File.OpenReadStream();
            return Ok(await _upcoming.UploadCoverAsync(id, stream, form.File.FileName, form.File.ContentType,
                form.File.Length, ct));
        }

        [HttpPost("{id:int}/pdf")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<UpcomingProjectDto>> UploadPdf(int id, [FromForm] UploadFileForm form, CancellationToken ct)
        {
            await using var stream = form.File.OpenReadStream();
            return Ok(await _upcoming.UploadPdfAsync(id, stream, form.File.FileName, form.File.Length, ct));
        }

        [HttpDelete("{id:int}/pdf")]
        public async Task<ActionResult<UpcomingProjectDto>> DeletePdf(int id, CancellationToken ct)
            => Ok(await _upcoming.DeletePdfAsync(id, ct));
    }
}
