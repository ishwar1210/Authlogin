using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace Authlogin.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly IConfiguration _config;
        public HealthController(IConfiguration config) => _config = config;

        [HttpGet("db")]
        public async Task<IActionResult> Db()
        {
            var cs = _config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(cs))
                return Problem(detail: "Connection string 'DefaultConnection' not configured.", statusCode: 500);

            try
            {
                await using var conn = new MySqlConnection(cs);
                await conn.OpenAsync();
                await conn.CloseAsync();
                return Ok(new { status = "ok" });
            }
            catch (MySqlException ex)
            {
                return Problem(detail: ex.Message, title: "MySQL connection failed", statusCode: 500);
            }
            catch (Exception ex)
            {
                return Problem(detail: ex.Message, title: "Unexpected error", statusCode: 500);
            }
        }
    }
}
