using System.ComponentModel.DataAnnotations;

public class RegisterDto
{
    [Required]
    [MinLength(3)]
    public string Username { get; set; } = null!;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = null!;

    [Required]
    [MinLength(6)]
    public string Password { get; set; } = null!;

    public string? FullName { get; set; }

    // optional role requested during registration
    public string? Role { get; set; }
}

public class LoginDto
{
    [Required]
    public string Username { get; set; } = null!;

    [Required]
    public string Password { get; set; } = null!;
}   

public class AuthResultDto
{
    public string Token { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
}

// Forgot / Reset DTOs
public class ForgotDto
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = null!;
}

public class ResetDto
{
    [Required]
    public string Token { get; set; } = null!;

    [Required]
    [MinLength(6)]
    public string NewPassword { get; set; } = null!;
}