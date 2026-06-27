using Microsoft.AspNetCore.Mvc;
using NetworkConfigShared.Models;
using System.Runtime.Versioning;

namespace NetworkConfigService.Controllers
{
    [ApiController]
    [Route("api/network")]
    [SupportedOSPlatform("windows")]
    public class NetworkController : ControllerBase
    {
        private readonly NetworkService _networkService;
        private readonly ILogger<NetworkController> _logger;

        public NetworkController(NetworkService networkService, ILogger<NetworkController> logger)
        {
            _networkService = networkService;
            _logger = logger;
        }

        [HttpGet]
        public ActionResult<ApiResponse<NetworkSettings>> GetSettings([FromQuery] string adapterName = "Ethernet")
        {
            try
            {
                var settings = _networkService.GetCurrentSettings(adapterName);
                return Ok(ApiResponse<NetworkSettings>.Ok(settings));
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to get network settings.");
                return StatusCode(500, ApiResponse<NetworkSettings>.Fail(e.Message));
            }
        }

        [HttpPost]
        public ActionResult<ApiResponse<string>> ApplySettings([FromBody] NetworkSettings settings)
        {
            try
            {
                var (success, message) = _networkService.ApplySettings(settings);
                if (success)
                    return Ok(ApiResponse<string>.Ok("", message));
                return BadRequest(ApiResponse<string>.Fail(message));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to apply network settings.");
                return StatusCode(500, ApiResponse<string>.Fail(ex.Message));
            }
        }

        [HttpGet("adapters")]
        public ActionResult<ApiResponse<List<string>>> GetAdapters()
        {
            try
            {
                var adapters = _networkService.GetAdapterNames();
                return Ok(ApiResponse<List<string>>.Ok(adapters));
            }
            catch(Exception e)
            {
                _logger.LogError(e, "Faiuled to get adapter list.");
                return StatusCode(500, ApiResponse<List<string>>.Fail(e.Message));
            }
        }
    }
}
