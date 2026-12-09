using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Infrastructure;
using Portfolio_Phong.Services;

namespace Portfolio_Phong.Controllers.Admin
{
    /// <summary>API quản trị chung của website. Cần header X-Admin-Key.</summary>
    [ApiController]
    [Route("api/admin/site")]
    [AdminApiKey]
    public class AdminSiteController : ControllerBase
    {
        private readonly SiteSnapshotPublisher _snapshot;

        public AdminSiteController(SiteSnapshotPublisher snapshot) => _snapshot = snapshot;

        /// <summary>
        /// Dựng lại snapshot.json ngay (bình thường tự chạy sau mỗi lần lưu). Bản cũ được sao lưu vào site/backups/.
        /// Số video tụt quá một nửa → 409, trừ khi force=true (vd đã cố ý xoá nhiều video).
        /// </summary>
        [HttpPost("snapshot")]
        public async Task<IActionResult> RebuildSnapshot([FromQuery] bool force, CancellationToken ct)
        {
            var s = await _snapshot.PublishNowAsync(force, ct);
            return Ok(new { s.GeneratedAt, Videos = s.Videos.Count, Upcoming = s.Upcoming.Count });
        }
    }
}
