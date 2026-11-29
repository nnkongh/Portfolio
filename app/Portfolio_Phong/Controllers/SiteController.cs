using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Data;

namespace Portfolio_Phong.Controllers
{
    /// <summary>API public: thông tin chung của website.</summary>
    [ApiController]
    [Route("api/site")]
    public class SiteController : ControllerBase
    {
        private readonly AppDbContext _db;

        public SiteController(AppDbContext db) => _db = db;

        /// <summary>Thời điểm nội dung website thay đổi gần nhất (dòng "Last update" ở trang chủ).</summary>
        [HttpGet("last-updated")]
        public async Task<ActionResult<LastUpdatedDto>> GetLastUpdated(CancellationToken ct)
            => Ok(new LastUpdatedDto(await _db.GetLastUpdatedAsync(ct)));

        public record LastUpdatedDto(DateTime? LastUpdatedAt);
    }
}
