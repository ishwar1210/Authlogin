using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using BCrypt.Net;
using System.Security.Authentication;
using System.Security.Cryptography;

public class AuthService : IAuthService
{
    private readonly IUserRepository _repo;
    private readonly IConfiguration _config;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IUserRepository repo, IConfiguration config, ILogger<AuthService> logger)
    {
        _repo = repo;
        _config = config;
        _logger = logger;
    }

    public async Task<int> RegisterAsync(RegisterDto dto, string role = "Employee")
    {
        var exists = await _repo.GetByUsernameAsync(dto.Username);
        if (exists != null) throw new Exception("Username already exists");

        var user = new User
        {
            Username = dto.Username,
            Email = dto.Email,
            FullName = dto.FullName,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password)
        };

        var userId = await _repo.CreateUserAsync(user);
        await _repo.AssignRoleAsync(userId, role);
        return userId;
    }

    public async Task<AuthResultDto> LoginAsync(LoginDto dto)
    {
        // defensive null checks to avoid ArgumentNullException from BCrypt.Verify
        if (dto == null || string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
            throw new AuthenticationException("Invalid credentials");

        var user = await _repo.GetByUsernameAsync(dto.Username);
        if (user == null || string.IsNullOrWhiteSpace(user.PasswordHash))
            throw new AuthenticationException("Invalid credentials");

        // now safe to call Verify
        if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
            throw new AuthenticationException("Invalid credentials");

        var roles = (await _repo.GetUserRolesAsync(user.Id)).ToArray();

        var claims = new List<Claim> {
            new Claim(JwtRegisteredClaimNames.Sub, user.Username),
            new Claim("uid", user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username)
        };
        foreach (var r in roles) claims.Add(new Claim(ClaimTypes.Role, r));

        var jwtSection = _config.GetSection("Jwt");
        var keyValue = jwtSection["Key"];
        var issuer = jwtSection["Issuer"];
        var audience = jwtSection["Audience"];
        var expiresStr = jwtSection["ExpiresMinutes"];
        if (string.IsNullOrWhiteSpace(keyValue) || string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(expiresStr))
            throw new InvalidOperationException("Jwt configuration values (Key, Issuer, Audience, ExpiresMinutes) must be present.");

        if (!double.TryParse(expiresStr, out var expiresMinutes))
            throw new InvalidOperationException("Jwt:ExpiresMinutes must be a number.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyValue));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var expires = DateTime.UtcNow.AddMinutes(expiresMinutes);
        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds
        );

        var tokenStr = new JwtSecurityTokenHandler().WriteToken(token);
        return new AuthResultDto { Token = tokenStr, ExpiresAt = expires };
    }

    // request password reset: returns plain token (for dev/testing). In production send email and return null.
    public async Task<string?> RequestPasswordResetAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;

        var user = await _repo.GetByEmailAsync(email.Trim());
        if (user == null)
        {
            // do not reveal existence; return null to caller (or success without token)
            _logger.LogInformation("Password reset requested for non-existing email: {Email}", email);
            return null;
        }

        // generate secure token
        var bytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(bytes)
            .Replace("+", "-").Replace("/", "_").TrimEnd('=');

        // store hash of token
        using var sha = SHA256.Create();
        var tokenHashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(token));
        var tokenHash = BitConverter.ToString(tokenHashBytes).Replace("-", "").ToLowerInvariant();

        var expiresAt = DateTime.UtcNow.AddHours(1);
        await _repo.CreatePasswordResetTokenAsync(user.Id, tokenHash, expiresAt);

        // TODO: send email with reset link (example: https://your-app/reset?token={token})
        _logger.LogInformation("Password reset token created for user {UserId}. Token (dev): {Token}", user.Id, token);

        // returning token for frontend/dev convenience; remove in production
        return token;
    }

    public async Task<bool> ResetPasswordAsync(string token, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(newPassword))
            throw new InvalidOperationException("Token and new password are required.");

        using var sha = SHA256.Create();
        var tokenHashBytes = sha.ComputeHash(Encoding.UTF8.GetBytes(token));
        var tokenHash = BitConverter.ToString(tokenHashBytes).Replace("-", "").ToLowerInvariant();

        var userId = await _repo.GetUserIdByPasswordResetTokenHashAsync(tokenHash);
        if (userId == null)
            return false;

        var newHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _repo.UpdateUserPasswordHashAsync(userId.Value, newHash);
        await _repo.DeletePasswordResetAsync(userId.Value);

        _logger.LogInformation("Password reset completed for user {UserId}", userId.Value);
        return true;
    }
}