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

public sealed class AuthService(AppDbContext db, IConfiguration configuration)
{
    private static readonly char[] CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".ToCharArray();
    private readonly PasswordHasher<Account> passwordHasher = new();

    public async Task<string> GenerateUniqueAccountCodeAsync()
    {
        while (true)
        {
            var chars = new char[8];
            chars[0] = 'G';
            chars[1] = 'A';
            for (var i = 2; i < 8; i++)
            {
                chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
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

    public async Task<LoginResponse?> LoginAsync(LoginRequest request)
    {
        var username = request.Username.Trim();
        var account = await db.Accounts
            .Include(a => a.Role)
            .SingleOrDefaultAsync(item => item.Username == username);

        if (account is null || passwordHasher.VerifyHashedPassword(account, account.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            return null;

        var roleName = account.Role?.Name ?? "Player";
        var keyText = configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT signing key is not configured.");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyText));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Name, account.Username),
            new Claim(ClaimTypes.Role, roleName)
        };
        var token = new JwtSecurityToken(
            claims: claims,
            expires: DateTime.UtcNow.AddDays(1),
            signingCredentials: credentials);

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), account.Username, roleName);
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

        if (request.NewPassword == request.CurrentPassword)
            return (false, "Mật khẩu mới không được trùng mật khẩu cũ");

        account.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
        await db.SaveChangesAsync();

        return (true, null);
    }

    public async Task EnsureAdminAsync()
    {
        var adminUsername = configuration["SeedAdmin:Username"] ?? "admin";
        var adminPassword = configuration["SeedAdmin:Password"] ?? "Admin@123";

        var adminUser = await db.Accounts.SingleOrDefaultAsync(a => a.Username == adminUsername);
        if (adminUser != null)
        {
            adminUser.RoleId = 1;
            if (string.IsNullOrEmpty(adminUser.AccountCode))
            {
                adminUser.AccountCode = await GenerateUniqueAccountCodeAsync();
            }
            if (passwordHasher.VerifyHashedPassword(adminUser, adminUser.PasswordHash, adminPassword) == PasswordVerificationResult.Failed)
            {
                adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, adminPassword);
            }
            await db.SaveChangesAsync();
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
    }
}
