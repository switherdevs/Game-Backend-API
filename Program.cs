using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameApi.Data;
using GameApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Console;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Mọi dòng log đều đi qua RedactingConsoleFormatter để che token/key qua TokenRedactor
builder.Logging.ClearProviders();
builder.Logging.AddConsoleFormatter<RedactingConsoleFormatter, ConsoleFormatterOptions>();
builder.Logging.AddConsole(options => options.FormatterName = RedactingConsoleFormatter.FormatterName);

var allowedOrigins = builder.Configuration.GetSection("Security:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeConverter());
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// Bật AllowCredentials để trình duyệt gửi kèm cookie auth_token từ Frontend
builder.Services.AddCors(options => options.AddPolicy("fe", policy =>
    policy.WithOrigins(allowedOrigins)
        .WithMethods("GET", "POST", "PUT", "DELETE")
        .WithHeaders("Content-Type", "Accept")
        .AllowCredentials()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Game API", Version = "v1" });
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
var serverVersion = new MySqlServerVersion(new Version(8, 0, 0));
builder.Services.AddDbContext<AppDbContext>(options => options.UseMySql(connectionString, serverVersion));

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CharacterService>();
builder.Services.AddScoped<TopupService>();
builder.Services.AddScoped<AdminService>();

// Singleton để giữ cùng ServerIdentity và bảng ánh xạ session key suốt vòng đời tiến trình
builder.Services.AddSingleton<ServerIdentity>();
builder.Services.AddSingleton<AuthTokenProtector>();

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is not configured.");
if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = ClaimTypes.Role
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            // Chặn đọc trực tiếp Authorization header; chỉ lấy JWT nội bộ từ session key hợp lệ
            context.Token = null;

            var protector = context.HttpContext.RequestServices.GetRequiredService<AuthTokenProtector>();
            var cookie = context.Request.Cookies[AuthTokenProtector.CookieName];
            var jwt = protector.TryUnprotect(cookie);

            if (string.IsNullOrEmpty(jwt))
            {
                context.NoResult();
                return Task.CompletedTask;
            }

            context.Token = jwt;
            return Task.CompletedTask;
        },

        OnTokenValidated = context =>
        {
            var serverIdentity = context.HttpContext.RequestServices.GetRequiredService<ServerIdentity>();
            var tokenServerId = context.Principal?.FindFirst(AuthService.ServerIdentityClaim)?.Value;

            if (!AuthService.IsSameServerIdentity(tokenServerId, serverIdentity.Id))
                context.Fail("Token was issued by a previous server process.");

            return Task.CompletedTask;
        },

        OnAuthenticationFailed = context =>
        {
            var logger = context.HttpContext.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("GameApi.Auth");
            logger.LogDebug(
                "Authentication failed: {Reason}",
                TokenRedactor.Redact(context.Exception.Message));
            return Task.CompletedTask;
        },

        OnChallenge = async context =>
        {
            context.HandleResponse();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { message = "Chưa đăng nhập hoặc phiên đã hết hạn." });
        },

        OnForbidden = async context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { message = "Bạn không có quyền truy cập." });
        }
    };
});

builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    await authService.EnsureAdminAsync();
}

// Lưới an toàn cuối: đặt trước UseExceptionHandler để quét cả response 500
app.UseMiddleware<TokenLeakGuardMiddleware>();

app.UseExceptionHandler(exceptionApp =>
{
    exceptionApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        if (feature?.Error is { } error)
        {
            var logger = context.RequestServices
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("GameApi.UnhandledException");

            logger.LogError(
                "Unhandled exception for {Method} {Path}: {Exception}",
                context.Request.Method,
                TokenRedactor.Redact(context.Request.Path.Value),
                TokenRedactor.RedactException(error));
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { message = "Đã xảy ra lỗi trên máy chủ." });
    });
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    app.MapGet("/api/__diagnostics/throw", () =>
    {
        const string rawJwt =
            "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJkaWFnbm9zdGljIn0." +
            "c2lnbmF0dXJlLWZvci1yZWRhY3Rpb24tdGVzdA";
        var sessionKey = "key_" + new string('Q', 44);

        throw new InvalidOperationException(
            $"Diagnostic failure. token={rawJwt} Cookie: auth_token={sessionKey} " +
            $"Authorization: Bearer {rawJwt}");
    }).AllowAnonymous();

    app.MapGet("/api/__diagnostics/echo-token", () =>
    {
        const string rawJwt =
            "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJkaWFnbm9zdGljIn0." +
            "c2lnbmF0dXJlLWZvci1yZWRhY3Rpb24tdGVzdA";

        return Results.Ok(new
        {
            username = "diagnostic",
            token = rawJwt,
            authToken = "key_" + new string('Q', 44),
            authorization = "Bearer " + rawJwt
        });
    }).AllowAnonymous();

    app.MapGet("/api/__diagnostics/expired-cookie", (
        HttpContext http,
        ServerIdentity serverIdentity,
        AuthTokenProtector protector) =>
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var expiredJwt = new JwtSecurityToken(
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Name, "admin"),
                new Claim(ClaimTypes.Role, "Admin"),
                new Claim(AuthService.ServerIdentityClaim, serverIdentity.Id)
            ],
            notBefore: DateTime.UtcNow.AddHours(-3),
            expires: DateTime.UtcNow.AddHours(-2),
            signingCredentials: credentials);

        var rawJwt = new JwtSecurityTokenHandler().WriteToken(expiredJwt);

        http.Response.Cookies.Append(
            AuthTokenProtector.CookieName,
            protector.Protect(rawJwt),
            protector.CreateCookieOptions(http.Request));

        return Results.Ok(new
        {
            note = "Đã đặt session key trỏ tới JWT hết hạn. Gọi /api/auth/me để thấy bị từ chối 401."
        });
    }).AllowAnonymous();
}

app.UseCors("fe");

// Vì cookie phiên là SameSite=None (API khác host Frontend), bù lại bằng kiểm tra Origin/Referer.
app.UseMiddleware<CsrfOriginGuardMiddleware>();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

internal sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetDateTime();
        return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind == DateTimeKind.Utc
            ? value
            : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        writer.WriteStringValue(utc.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"));
    }
}

internal sealed class NullableUtcDateTimeConverter : JsonConverter<DateTime?>
{
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        var value = reader.GetDateTime();
        return value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }

    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        var utc = value.Value.Kind == DateTimeKind.Utc
            ? value.Value
            : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
        writer.WriteStringValue(utc.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"));
    }
}