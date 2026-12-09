using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using GameApi.Data;
using GameApi.DTOs;
using GameApi.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GameApi.Services;

public sealed record AuthSessionPayload(string SessionKey, string Username, string Role);

public sealed class AuthService(
    AppDbContext db,
    IConfiguration configuration,
    ServerIdentity serverIdentity,
    AuthTokenProtector tokenProtector,
    ILogger<AuthService> logger)
{
    // Claim lưu định danh tiến trình server để từ chối token cũ sau khi restart
    public const string ServerIdentityClaim = "sid";

    private static readonly char[] CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".ToCharArray();
    private readonly PasswordHasher<Account> passwordHasher = new();

    public async Task<string> GenerateUniqueAccountCodeAsync()
    {
        // Sinh mã tài khoản ngẫu nhiên dạng GAxxxxxx và kiểm tra trùng trong DB
        while (true)
        {
            var chars = new char[8];
            chars[0] = 'G';
            chars[1] = 'A';
            for (var i = 2; i < 8; i++)
            {
                chars[i] = CodeAlphabet[Random.Shared.Next(CodeAlphabet.Length)];
            }

            var code = new string(chars);
            if (!await db.Accounts.AnyAsync(a => a.AccountCode == code))
            {
                return code;
            }
        }
    }

    public async Task<AccountResponse?> RegisterAsync(RegisterRequest request)
    {
        var username = request.Username.Trim();
        if (await db.Accounts.AnyAsync(account => account.Username == username))
            return null;

        var accountCode = await GenerateUniqueAccountCodeAsync();
        var account = new Account
        {
            Username = username,
            PasswordHash = string.Empty,
            AccountCode = accountCode,
            Balance = 0,
            RoleId = 2 // Player
        };
        account.PasswordHash = passwordHasher.HashPassword(account, request.Password);

        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        return new AccountResponse(account.Id, account.Username, account.AccountCode);
    }

    public async Task<AuthSessionPayload?> LoginAsync(LoginRequest request)
    {
        var username = request.Username.Trim();
        var account = await db.Accounts
            .Include(a => a.Role)
            .SingleOrDefaultAsync(item => item.Username == username);

        // Kiểm tra tồn tại tài khoản và xác thực mật khẩu băm
        if (account is null
            || passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var roleName = account.Role?.Name ?? "Player";
        var rawJwt = CreateJwt(account.Id, account.Username, roleName);

        // Giấu JWT vào session key (key_<random>) trên server, không trả JWT thô
        var sessionKey = tokenProtector.Protect(rawJwt);

        logger.LogDebug(
            "Issued session key {MaskedKey} for account id {AccountId}.",
            AuthTokenProtector.MaskToken(sessionKey),
            account.Id);

        return new AuthSessionPayload(sessionKey, account.Username, roleName);
    }

    public void Logout(string? cookieValue)
    {
        tokenProtector.Revoke(cookieValue);
    }

    private string CreateJwt(int accountId, string username, string roleName)
    {
        var keyText = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(keyText))
            throw new InvalidOperationException("JWT signing key is not configured.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        // Gắn claim "sid" theo serverIdentity.Id để token cũ bị vô hiệu khi restart server
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, accountId.ToString()),
            new Claim(ClaimTypes.Name, username),
            new Claim(ClaimTypes.Role, roleName),
            new Claim(ServerIdentityClaim, serverIdentity.Id)
        };

        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddDays(1),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static bool IsSameServerIdentity(string? tokenServerId, string currentServerId)
    {
        if (string.IsNullOrEmpty(tokenServerId) || string.IsNullOrEmpty(currentServerId))
            return false;

        var left = Encoding.UTF8.GetBytes(tokenServerId);
        var right = Encoding.UTF8.GetBytes(currentServerId);
        return CryptographicOperations.FixedTimeEquals(left, right);
    }

    public async Task<AccountProfileResponse?> GetProfileAsync(int accountId)
    {
        var account = await db.Accounts
            .Include(a => a.Role)
            .SingleOrDefaultAsync(a => a.Id == accountId);

        if (account is null)
            return null;

        return new AccountProfileResponse(
            account.Id,
            account.Username,
            account.Role?.Name ?? "Player",
            account.AccountCode,
            account.Balance,
            account.CreatedAt
        );
    }

    public async Task<(bool Success, string? ErrorMessage)> ChangePasswordAsync(int accountId, ChangePasswordRequest request)
    {
        var account = await db.Accounts.FindAsync(accountId);
        if (account is null)
            return (false, "Không tìm thấy tài khoản");

        if (passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
            return (false, "Mật khẩu hiện tại không đúng");

        account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
        await db.SaveChangesAsync();

        return (true, null);
    }

    public async Task EnsureAdminAsync()
    {
        var adminUsername = Environment.GetEnvironmentVariable("SEED_ADMIN_USERNAME")
            ?? configuration["SeedAdmin:Username"];
        var adminPassword = Environment.GetEnvironmentVariable("SEED_ADMIN_PASSWORD")
            ?? configuration["SeedAdmin:Password"];

        if (string.IsNullOrWhiteSpace(adminUsername) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("SeedAdmin credentials are not configured; skipping admin initialization.");
            return;
        }

        var adminUser = await db.Accounts.SingleOrDefaultAsync(a => a.Username == adminUsername);
        if (adminUser != null)
        {
            var changed = false;
            if (adminUser.RoleId != 1)
            {
                adminUser.RoleId = 1;
                changed = true;
            }
            if (string.IsNullOrEmpty(adminUser.AccountCode))
            {
                adminUser.AccountCode = await GenerateUniqueAccountCodeAsync();
                changed = true;
            }
            if (changed)
            {
                await db.SaveChangesAsync();
            }
            return;
        }

        var accountCode = await GenerateUniqueAccountCodeAsync();
        var adminAccount = new Account
        {
            Username = adminUsername,
            PasswordHash = string.Empty,
            AccountCode = accountCode,
            Balance = 0,
            RoleId = 1
        };
        adminAccount.PasswordHash = passwordHasher.HashPassword(adminAccount, adminPassword);

        db.Accounts.Add(adminAccount);
        await db.SaveChangesAsync();
        logger.LogInformation("Initial admin account '{Username}' created from environment configuration.", adminUsername);
    }
}