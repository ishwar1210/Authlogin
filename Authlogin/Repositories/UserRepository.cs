using Dapper;
using MySqlConnector;
using System.Collections.Generic;
using System.Threading.Tasks;
using System;

public class UserRepository : IUserRepository
{
    private readonly IConfiguration _config;
    private readonly string _connString;

    public UserRepository(IConfiguration config)
    {
        _config = config;
        _connString = _config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
    }

    private MySqlConnection GetConn() => new MySqlConnection(_connString);

    public async Task<int> CreateUserAsync(User user)
    {
        using var conn = GetConn();
        var sql = @"INSERT INTO users (username, email, password_hash, full_name)
                    VALUES (@Username, @Email, @PasswordHash, @FullName);
                    SELECT LAST_INSERT_ID();";
        var id = await conn.ExecuteScalarAsync<int>(sql, user);
        return id;
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        using var conn = GetConn();
        var sql = @"
            SELECT
                id AS Id,
                username AS Username,
                email AS Email,
                password_hash AS PasswordHash,
                full_name AS FullName,
                created_at AS CreatedAt
            FROM users
            WHERE username = @username
            LIMIT 1";
        return await conn.QueryFirstOrDefaultAsync<User>(sql, new { username });
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        using var conn = GetConn();
        var sql = @"
            SELECT
                id AS Id,
                username AS Username,
                email AS Email,
                password_hash AS PasswordHash,
                full_name AS FullName,
                created_at AS CreatedAt
            FROM users
            WHERE email = @email
            LIMIT 1";
        return await conn.QueryFirstOrDefaultAsync<User>(sql, new { email });
    }

    public async Task<IEnumerable<string>> GetUserRolesAsync(int userId)
    {
        using var conn = GetConn();
        var sql = @"SELECT r.name FROM roles r
                    JOIN user_roles ur ON ur.role_id = r.id
                    WHERE ur.user_id = @userId";
        return await conn.QueryAsync<string>(sql, new { userId });
    }

    public async Task AssignRoleAsync(int userId, string roleName)
    {
        using var conn = GetConn();
        // ensure role exists; create it when missing
        var roleId = await conn.QueryFirstOrDefaultAsync<int?>("SELECT id FROM roles WHERE name = @name", new { name = roleName });
        if (roleId == null)
        {
            var insertSql = "INSERT INTO roles (name) VALUES (@name); SELECT LAST_INSERT_ID();";
            roleId = await conn.ExecuteScalarAsync<int?>(insertSql, new { name = roleName });
        }

        await conn.ExecuteAsync("INSERT IGNORE INTO user_roles (user_id, role_id) VALUES (@u, @r)",
            new { u = userId, r = roleId.Value });
    }

    // added: return users that are assigned the specified role
    public async Task<IEnumerable<User>> GetUsersByRoleAsync(string roleName)
    {
        using var conn = GetConn();
        var sql = @"
            SELECT
                u.id AS Id,
                u.username AS Username,
                u.email AS Email,
                u.password_hash AS PasswordHash,
                u.full_name AS FullName,
                u.created_at AS CreatedAt
            FROM users u
            JOIN user_roles ur ON ur.user_id = u.id
            JOIN roles r ON r.id = ur.role_id
            WHERE r.name = @roleName";
        return await conn.QueryAsync<User>(sql, new { roleName });
    }

    // Password reset implementations
    public async Task CreatePasswordResetTokenAsync(int userId, string tokenHash, DateTime expiresAt)
    {
        using var conn = GetConn();
        // ensure single token per user
        await conn.ExecuteAsync("DELETE FROM password_resets WHERE user_id = @userId", new { userId });

        var sql = @"INSERT INTO password_resets (user_id, token_hash, expires_at, created_at)
                    VALUES (@UserId, @TokenHash, @ExpiresAt, NOW())";
        await conn.ExecuteAsync(sql, new { UserId = userId, TokenHash = tokenHash, ExpiresAt = expiresAt });
    }

    public async Task<int?> GetUserIdByPasswordResetTokenHashAsync(string tokenHash)
    {
        using var conn = GetConn();
        var sql = @"SELECT user_id FROM password_resets
                    WHERE token_hash = @tokenHash
                      AND expires_at > UTC_TIMESTAMP()
                    LIMIT 1";
        return await conn.QueryFirstOrDefaultAsync<int?>(sql, new { tokenHash });
    }

    public async Task DeletePasswordResetAsync(int userId)
    {
        using var conn = GetConn();
        await conn.ExecuteAsync("DELETE FROM password_resets WHERE user_id = @userId", new { userId });
    }

    public async Task UpdateUserPasswordHashAsync(int userId, string newPasswordHash)
    {
        using var conn = GetConn();
        await conn.ExecuteAsync("UPDATE users SET password_hash = @hash WHERE id = @id", new { hash = newPasswordHash, id = userId });
    }
}