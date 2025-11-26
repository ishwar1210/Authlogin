using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Authlogin.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly IUserRepository _repo;
        private readonly IAuthService _auth;
        private readonly ILogger<UsersController> _logger;

        public UsersController(IUserRepository repo, IAuthService auth, ILogger<UsersController> logger)
        {
            _repo = repo;
            _auth = auth;
            _logger = logger;
        }

        // GET: api/users/managers
        [HttpGet("managers")]
        [Authorize] // require authentication; adjust roles if you want public access
        public async Task<IActionResult> GetManagers()
        {
            var users = (await _repo.GetUsersByRoleAsync("Manager")).ToArray();
            var dtos = new List<UserDto>(users.Length);
            foreach (var u in users)
            {
                var roles = (await _repo.GetUserRolesAsync(u.Id)).ToArray();
                dtos.Add(new UserDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    Email = u.Email,
                    FullName = u.FullName,
                    CreatedAt = u.CreatedAt,
                    Roles = roles
                });
            }
            return Ok(dtos);
        }

        // GET: api/users/employees
        [HttpGet("employees")]
        [Authorize]
        public async Task<IActionResult> GetEmployees()
        {
            var users = (await _repo.GetUsersByRoleAsync("Employee")).ToArray();
            var dtos = new List<UserDto>(users.Length);
            foreach (var u in users)
            {
                var roles = (await _repo.GetUserRolesAsync(u.Id)).ToArray();
                dtos.Add(new UserDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    Email = u.Email,
                    FullName = u.FullName,
                    CreatedAt = u.CreatedAt,
                    Roles = roles
                });
            }
            return Ok(dtos);
        }

        // POST: api/users/managers
        [HttpPost("managers")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateManager([FromBody] RegisterDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            try
            {
                var id = await _auth.RegisterAsync(dto, role: "Manager");
                return Ok(new { id, role = "Manager" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CreateManager failed");
                return BadRequest(new { error = ex.Message });
            }
        }

        // POST: api/users/employees
        [HttpPost("employees")]
        [Authorize(Roles = "Admin,Manager")]
        public async Task<IActionResult> CreateEmployee([FromBody] RegisterDto dto)
        {
            if (!ModelState.IsValid) return ValidationProblem(ModelState);
            try
            {
                var id = await _auth.RegisterAsync(dto, role: "Employee");
                return Ok(new { id, role = "Employee" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "CreateEmployee failed");
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}