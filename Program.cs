using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GameApi.Data;
using GameApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Origin allowlist is configuration-driven (Security:AllowedOrigins__0 in production).
// Default keeps local development working without embedding secrets in source.
var allowedOrigins = builder.Configuration.GetSection("Security:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // MySQL trả DateTime không kèm Kind nên mặc định JSON thiếu hậu tố Z khiến trình duyệt
        // hiểu nhầm là giờ máy và lệch 7 tiếng. Mọi cột thời gian đều lưu UTC (Mục 9.1),
        // nên đánh dấu Unspecified là Utc trước khi serialize.
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
        options.JsonSerializerOptions.Converters.Add(new NullableUtcDateTimeConverter());
    });
builder.Services.AddCors(options => options.AddPolicy("fe", policy =>
    policy.WithOrigins(allowedOrigins)
        .WithMethods("GET", "POST", "PUT", "DELETE")
        .AllowAnyHeader()
        // Bắt buộc để trình duyệt gửi/nhận cookie auth_token cross-origin (3000 -> 5254).
        .AllowCredentials()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Game API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
    });
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
var serverVersion = new MySqlServerVersion(new Version(8, 0, 0));
builder.Services.AddDbContext<AppDbContext>(options => options.UseMySql(connectionString, serverVersion));

builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CharacterService>();
builder.Services.AddScoped<TopupService>();
builder.Services.AddScoped<AdminService>();

// Danh tính tiến trình: sinh mới mỗi lần khởi động -> token cũ bị từ chối sau restart.
builder.Services.AddSingleton<ServerIdentity>();
// Mã hoá/giải mã cookie auth_token (AES-256-GCM + HKDF-SHA256 từ Jwt:Key).
builder.Services.AddSingleton<AuthTokenProtector>();

var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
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
        RoleClaimType = System.Security.Claims.ClaimTypes.Role
    };

    options.Events = new JwtBearerEvents
    {
        // Trình duyệt gửi token qua cookie HttpOnly đã mã hoá, không qua header.
        OnMessageReceived = context =>
        {
            var protector = context.HttpContext.RequestServices.GetRequiredService<AuthTokenProtector>();
            var cookie = context.Request.Cookies[AuthTokenProtector.CookieName];
            var jwt = protector.TryUnprotect(cookie);
            if (jwt is not null)
                context.Token = jwt;

            return Task.CompletedTask;
        },

        // Lớp bảo vệ thứ hai: token mang claim "sid" phải khớp tiến trình server hiện tại.
        // Nhờ vậy cả cookie lẫn Bearer token phát ra trước restart đều bị từ chối (401).
        OnTokenValidated = context =>
        {
            var serverIdentity = context.HttpContext.RequestServices.GetRequiredService<ServerIdentity>();
            var tokenServerId = context.Principal?.FindFirst(AuthService.ServerIdentityClaim)?.Value;

            if (!string.Equals(tokenServerId, serverIdentity.Id, StringComparison.Ordinal))
                context.Fail("Token was issued by a previous server process.");

            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();

// Mục 7.3 bước 3: ngay sau Migrate (cùng scope) gọi EnsureAdmin để tạo tài khoản admin đầu tiên.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    await authService.EnsureAdminAsync();
}

app.UseExceptionHandler(exceptionApp =>
{
    exceptionApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { message = "Đã xảy ra lỗi trên máy chủ." });
    });
});

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors("fe");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

/// <summary>Serialize DateTime dạng UTC (có hậu tố Z) kể cả khi Kind là Unspecified.</summary>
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
