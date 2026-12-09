using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Infrastructure;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Controllers.Admin
{
    /// <summary>
    /// API quản trị video. Cần header X-Admin-Key.
    ///
    /// Luồng upload video lớn (khuyên dùng):
    ///   1. POST /api/admin/videos                      → tạo record + nhận Upload.UploadUrl (presigned PUT)
    ///   2. Client PUT file thẳng lên R2 bằng UploadUrl kèm Upload.RequiredHeaders
    ///   3. POST /api/admin/videos/{id}/confirm-upload  → video chuyển sang Ready
    ///
    /// Video nhỏ (CanUploadViaServer = true) có thể thay bước 2+3 bằng POST /api/admin/videos/{id}/file.
    /// </summary>
    [ApiController]
    [Route("api/admin/videos")]
    [AdminApiKey]
    public class AdminVideosController : ControllerBase
    {
        private readonly IVideoService _videos;

        public AdminVideosController(IVideoService videos) => _videos = videos;

        // ----- Truy vấn -----

        [HttpGet]
        public async Task<ActionResult<PagedResult<AdminVideoDto>>> Search([FromQuery] AdminVideoQuery query, CancellationToken ct)
            => Ok(await _videos.SearchAdminAsync(query, ct));

        [HttpGet("{id:int}")]
        public async Task<ActionResult<AdminVideoDto>> GetById(int id, CancellationToken ct)
            => Ok(await _videos.GetAdminAsync(id, ct));

        // ----- Upload -----

        /// <summary>Bước 1: tạo video (Pending) và nhận URL upload.</summary>
        [HttpPost]
        public async Task<ActionResult<CreateVideoResponse>> Create(CreateVideoRequest request, CancellationToken ct)
        {
            var result = await _videos.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = result.Video.Id }, result);
        }

        /// <summary>Cấp lại URL upload khi URL cũ hết hạn.</summary>
        [HttpPost("{id:int}/upload-url")]
        public async Task<ActionResult<UploadUrlResponse>> GetUploadUrl(int id, CancellationToken ct)
            => Ok(await _videos.GetUploadUrlAsync(id, ct));

        /// <summary>Bước 3: xác nhận đã upload thẳng lên R2 xong.</summary>
        [HttpPost("{id:int}/confirm-upload")]
        public async Task<ActionResult<AdminVideoDto>> ConfirmUpload(int id, ConfirmUploadRequest request, CancellationToken ct)
            => Ok(await _videos.ConfirmUploadAsync(id, request, ct));

        /// <summary>Upload file qua server (chỉ cho video nhỏ ≤ VideoUpload:MaxServerUploadSizeMB).</summary>
        [HttpPost("{id:int}/file")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<AdminVideoDto>> UploadFile(int id, [FromForm] UploadVideoFileForm form, CancellationToken ct)
        {
            await using var stream = form.File.OpenReadStream();
            return Ok(await _videos.UploadViaServerAsync(id, stream, form.File.FileName, form.File.ContentType,
                form.File.Length, form.DurationSeconds, ct));
        }

        [HttpPost("{id:int}/thumbnail")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<AdminVideoDto>> UploadThumbnail(int id, [FromForm] UploadFileForm form, CancellationToken ct)
        {
            await using var stream = form.File.OpenReadStream();
            return Ok(await _videos.UploadThumbnailAsync(id, stream, form.File.FileName, form.File.ContentType,
                form.File.Length, ct));
        }

        // ----- Ảnh phim -----

        [HttpPost("{id:int}/images")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<AdminVideoDto>> AddImage(int id, [FromForm] UploadVideoImageForm form, CancellationToken ct)
        {
            await using var stream = form.File.OpenReadStream();
            return Ok(await _videos.AddImageAsync(id, stream, form.File.FileName, form.File.ContentType,
                form.File.Length, form.Caption, ct));
        }

        [HttpDelete("{id:int}/images/{imageId:int}")]
        public async Task<ActionResult<AdminVideoDto>> DeleteImage(int id, int imageId, CancellationToken ct)
            => Ok(await _videos.DeleteImageAsync(id, imageId, ct));

        /// <summary>Video bị Failed → cho upload lại (cấp URL mới).</summary>
        [HttpPost("{id:int}/reupload")]
        public async Task<ActionResult<CreateVideoResponse>> Reupload(int id, CancellationToken ct)
            => Ok(await _videos.ResetForReuploadAsync(id, ct));

        /// <summary>Tạo lại bản preview nhẹ cho video nền (chạy nền; xem PreviewStatus để biết khi nào xong).</summary>
        [HttpPost("{id:int}/preview")]
        public async Task<ActionResult<AdminVideoDto>> RegeneratePreview(int id, CancellationToken ct)
            => Ok(await _videos.RegeneratePreviewAsync(id, ct));

        // ----- Cập nhật -----

        [HttpPut("{id:int}")]
        public async Task<ActionResult<AdminVideoDto>> Update(int id, UpdateVideoRequest request, CancellationToken ct)
            => Ok(await _videos.UpdateAsync(id, request, ct));

        [HttpPut("{id:int}/featured")]
        public async Task<ActionResult<AdminVideoDto>> SetFeatured(int id, SetFeaturedRequest request, CancellationToken ct)
            => Ok(await _videos.SetFeaturedAsync(id, request.IsFeatured, ct));

        // ----- Xoá -----

        /// <summary>Xoá mềm (vào thùng rác, có thể khôi phục).</summary>
        [HttpDelete("{id:int}")]
        public async Task<ActionResult<AdminVideoDto>> SoftDelete(int id, CancellationToken ct)
            => Ok(await _videos.SoftDeleteAsync(id, ct));

        [HttpPost("{id:int}/restore")]
        public async Task<ActionResult<AdminVideoDto>> Restore(int id, CancellationToken ct)
            => Ok(await _videos.RestoreAsync(id, ct));

        /// <summary>Xoá vĩnh viễn record + file trên R2. Không khôi phục được.</summary>
        [HttpDelete("{id:int}/permanent")]
        public async Task<IActionResult> DeletePermanent(int id, CancellationToken ct)
        {
            await _videos.DeletePermanentAsync(id, ct);
            return NoContent();
        }
    }
}
