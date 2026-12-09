namespace GameApi.Services;

/// <summary>
/// Chặn CSRF cho các request làm thay đổi trạng thái (POST/PUT/PATCH/DELETE).
/// </summary>
/// <remarks>
/// Vì cookie phiên phải là <c>SameSite=None</c> (API nằm khác host với Frontend),
/// trình duyệt sẽ gửi cookie kèm cả request cross-site — đúng cơ chế mà CSRF lợi dụng.
/// Bù lại, middleware này chỉ cho phép request có <c>Origin</c> (hoặc <c>Referer</c>)
/// nằm trong danh sách origin được cấu hình. Request không kèm cookie phiên được bỏ qua
/// để không ảnh hưởng Swagger/curl/Unity (vốn dùng Bearer hoặc không cần phiên).
/// </remarks>
public sealed class CsrfOriginGuardMiddleware(
    RequestDelegate next,
    IConfiguration configuration,
    ILogger<CsrfOriginGuardMiddleware> logger)
{
    private static readonly string[] StateChangingMethods = ["POST", "PUT", "PATCH", "DELETE"];

    private readonly string[] _allowedOrigins = configuration
        .GetSection("Security:AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000"];

    public async Task InvokeAsync(HttpContext context)
    {
        if (!RequiresCheck(context))
        {
            await next(context);
            return;
        }

        if (!IsAllowedOrigin(context.Request, out var presented))
        {
            logger.LogWarning(
                "CSRF guard rejected {Method} {Path} from origin {Origin}.",
                context.Request.Method,
                TokenRedactor.Redact(context.Request.Path.Value),
                TokenRedactor.Redact(presented ?? "<none>"));

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { message = "Yêu cầu bị từ chối do nguồn gửi không hợp lệ." });
            return;
        }

        await next(context);
    }

    /// <summary>Chỉ kiểm tra khi request làm thay đổi trạng thái VÀ có kèm cookie phiên.</summary>
    private static bool RequiresCheck(HttpContext context)
    {
        if (!StateChangingMethods.Contains(context.Request.Method, StringComparer.OrdinalIgnoreCase))
            return false;

        // Không có cookie phiên => không thể bị CSRF (không có quyền nào để mượn).
        return context.Request.Cookies.ContainsKey(AuthTokenProtector.CookieName);
    }

    private bool IsAllowedOrigin(HttpRequest request, out string? presented)
    {
        presented = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(presented))
        {
            // Một số trình duyệt/ngữ cảnh không gửi Origin; Referer là nguồn dự phòng.
            presented = request.Headers.Referer.ToString();
            if (string.IsNullOrEmpty(presented))
                return false;

            if (!Uri.TryCreate(presented, UriKind.Absolute, out var refererUri))
                return false;

            presented = refererUri.GetLeftPart(UriPartial.Authority);
        }

        if (!Uri.TryCreate(presented, UriKind.Absolute, out var originUri))
            return false;

        // Cùng origin với API => không thể là CSRF (kẻ tấn công không tạo được request same-origin).
        // Nhờ vậy Swagger UI và các công cụ gọi trực tiếp API vẫn dùng được.
        if (IsSameOriginAsApi(originUri, request))
            return true;

        var normalized = originUri.GetLeftPart(UriPartial.Authority);
        return _allowedOrigins.Any(allowed =>
            string.Equals(
                allowed.TrimEnd('/'),
                normalized,
                StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSameOriginAsApi(Uri origin, HttpRequest request)
    {
        if (!string.Equals(origin.Host, request.Host.Host, StringComparison.OrdinalIgnoreCase))
            return false;

        // Cùng scheme (đã tính tới trường hợp chạy sau reverse proxy).
        var requestScheme = request.Scheme;
        return string.Equals(origin.Scheme, requestScheme, StringComparison.OrdinalIgnoreCase);
    }
}
