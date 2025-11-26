using System.Collections.Generic;
using System.Threading.Tasks;

public interface IUserRepository
{
    Task<int> CreateUserAsync(User user);
    Task<User?> GetByUsernameAsync(string username);
    Task<User?> GetByEmailAsync(string email);
    Task<IEnumerable<string>> GetUserRolesAsync(int userId);
    Task AssignRoleAsync(int userId, string roleName);

    // added: get users that have a specific role
    Task<IEnumerable<User>> GetUsersByRoleAsync(string roleName);

    // password reset support
    Task CreatePasswordResetTokenAsync(int userId, string tokenHash, DateTime expiresAt);
    Task<int?> GetUserIdByPasswordResetTokenHashAsync(string tokenHash);
    Task DeletePasswordResetAsync(int userId);
    Task UpdateUserPasswordHashAsync(int userId, string newPasswordHash);
}

