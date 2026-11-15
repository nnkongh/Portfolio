using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Controllers
{
    /// <summary>API public: dự án sắp ra mắt (trang Coming Soon).</summary>
    [ApiController]
    [Route("api/upcoming")]
    public class UpcomingController : ControllerBase
    {
        private readonly IUpcomingService _upcoming;

        public UpcomingController(IUpcomingService upcoming) => _upcoming = upcoming;

        [HttpGet]
        public async Task<ActionResult<List<UpcomingProjectDto>>> GetAll(CancellationToken ct)
            => Ok(await _upcoming.GetPublishedAsync(ct));

        [HttpGet("{id:int}")]
        public async Task<ActionResult<UpcomingProjectDto>> GetById(int id, CancellationToken ct)
            => Ok(await _upcoming.GetPublishedAsync(id, ct));
    }
}
