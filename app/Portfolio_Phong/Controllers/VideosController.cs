using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Controllers
{
    /// <summary>API public: xem danh sách / chi tiết video.</summary>
    [ApiController]
    [Route("api/videos")]
    public class VideosController : ControllerBase
    {
        private readonly IVideoService _videos;

        public VideosController(IVideoService videos) => _videos = videos;

        /// <summary>Danh sách video (nổi bật trước, mới nhất), có tìm kiếm + phân trang.</summary>
        [HttpGet]
        public async Task<ActionResult<PagedResult<VideoDto>>> Search([FromQuery] VideoQuery query, CancellationToken ct)
            => Ok(await _videos.SearchPublicAsync(query, ct));

        /// <summary>Danh sách category đang có video.</summary>
        [HttpGet("categories")]
        public async Task<ActionResult<List<string>>> GetCategories(CancellationToken ct)
            => Ok(await _videos.GetCategoriesAsync(ct));

        /// <summary>Chi tiết video, kèm URL xem (public URL hoặc presigned 1 giờ).</summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<VideoDto>> GetById(int id, CancellationToken ct)
            => Ok(await _videos.GetPublicAsync(id, ct));

        /// <summary>Tăng lượt xem (gọi khi người xem bấm play).</summary>
        [HttpPost("{id:int}/views")]
        public async Task<IActionResult> IncrementView(int id, CancellationToken ct)
        {
            await _videos.IncrementViewAsync(id, ct);
            return NoContent();
        }
    }
}
