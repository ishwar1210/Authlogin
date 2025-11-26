public interface IAuthService
{
    Task<AuthResultDto> LoginAsync(LoginDto dto);
    Task<int> RegisterAsync(RegisterDto dto, string role = "Employee");

    // password reset
    Task<string?> RequestPasswordResetAsync(string email); // returns plain token in dev/testing; in prod send via email
    Task<bool> ResetPasswordAsync(string token, string newPassword);
}