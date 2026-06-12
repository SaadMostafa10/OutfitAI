using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Services.Abstractions.Dashboard;
using Shared.Dtos.AuthDtos;
using Shared.Dtos.OutfitDtos;

namespace OutfitAI.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    //[Authorize]
    public class AnalyticsController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;
        public AnalyticsController(IDashboardService dashboardService)
        {
            _dashboardService = dashboardService;
        }

        [HttpGet("dashboard")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DashboardAnalyticsDto))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError, Type = typeof(ErrorDetails))]
        public async Task<ActionResult<DashboardAnalyticsDto>> GetDashboard()
        {
            var analytics = await _dashboardService.GetDashboardAnalyticsAsync();
            return Ok(analytics);
        }
    }
}
