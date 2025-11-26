using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Authentication;

namespace Authlogin.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _auth;
        private readonly ILogger<AuthController> _logger;

        public AuthController(IAuthService auth, ILogger<AuthController> logger)
        {
            _auth = auth;
            _logger = logger;
        }

        // removed public self-registration: employees must be created by Manager (employee) or Admin (manager)
        // Admin -> create Manager
        [HttpPost("register/manager")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> RegisterManager([FromBody] RegisterDto dto)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            try
            {
                // ignore dto.Role to prevent elevation by client
                var id = await _auth.RegisterAsync(dto, role: "Manager");
                return Ok(new { id, role = "Manager" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Register failed");
                return BadRequest(new { error = ex.Message });
            }
        }

        // protected registration that allows role creation based on caller's role
        [HttpPost("register/with-role")]
        [Authorize]
        public async Task<IActionResult> RegisterWithRole([FromBody] RegisterDto dto)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            var desiredRole = string.IsNullOrWhiteSpace(dto.Role) ? "Employee" : dto.Role.Trim();

            // role-based rules:
            // - Admin can create Admin, Manager, Employee
            // - Manager can create Employee only
            if (desiredRole.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                desiredRole.Equals("Manager", StringComparison.OrdinalIgnoreCase))
            {
                if (!User.IsInRole("Admin"))
                    return Forbid(); // only admin may create Admin/Manager
            }
            else if (desiredRole.Equals("Employee", StringComparison.OrdinalIgnoreCase))
            {
                if (!(User.IsInRole("Admin") || User.IsInRole("Manager")))
                    return Forbid(); // only Admin or Manager may create Employee via this endpoint
            }
            else
            {
                return BadRequest(new { error = "Unknown role requested." });
            }

            try
            {
                var id = await _auth.RegisterAsync(dto, role: desiredRole);
                return Ok(new { id, role = desiredRole });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Protected register failed");
                return BadRequest(new { error = ex.Message });
            }
        }

        // POST: api/auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            try
            {
                var result = await _auth.LoginAsync(dto);
                if (result == null || string.IsNullOrEmpty(result.Token))
                    return Unauthorized();
                return Ok(result);
            }
            catch (AuthenticationException ex)
            {
                _logger.LogWarning(ex, "Authentication failed for {User}", dto?.Username);
                return Unauthorized(new { error = "Invalid username or password." });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "JWT configuration error");
                return StatusCode(500, new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected login error");
                return StatusCode(500, new { error = "Unexpected error" });
            }
        }

        // POST: api/auth/forgot
        [HttpPost("forgot")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            try
            {
                var token = await _auth.RequestPasswordResetAsync(dto.Email);
                // For security do not reveal whether email exists. In development we return token so frontend can use it.
                return Ok(new { message = "If an account exists for the provided email, reset instructions were sent.", token });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Forgot password error");
                return StatusCode(500, new { error = "Unexpected error" });
            }
        }

        // POST: api/auth/reset
        [HttpPost("reset")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);

            try
            {
                var ok = await _auth.ResetPasswordAsync(dto.Token, dto.NewPassword);
                if (!ok) return BadRequest(new { error = "Invalid or expired token." });
                return Ok(new { message = "Password has been reset." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Reset password error");
                return StatusCode(500, new { error = "Unexpected error" });
            }
        }
    }
}
