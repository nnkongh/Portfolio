using Microsoft.AspNetCore.Mvc;
using Portfolio_Phong.Dtos;
using Portfolio_Phong.Services.Interfaces;

namespace Portfolio_Phong.Controllers
{
    /// <summary>API public: thông tin cá nhân.</summary>
    [ApiController]
    [Route("api/profile")]
    public class ProfileController : ControllerBase
    {
        private readonly IProfileService _profiles;

        public ProfileController(IProfileService profiles) => _profiles = profiles;

        [HttpGet]
        public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct)
            => Ok(await _profiles.GetPublicAsync(ct));
    }
}
