namespace SolvoSky.Easm.Api.Middleware;

/// <summary>
/// Adds security headers to every response (docs/foundation/08). Registered via OnStarting so that error
/// responses written by the exception handler get them as well. HSTS is added by UseHsts outside Development.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    private const string ApiContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    private readonly bool _isDevelopment = environment.IsDevelopment();

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var (http, isDevelopment) = ((HttpContext, bool))state;
            Apply(http, isDevelopment);
            return Task.CompletedTask;
        }, (context, _isDevelopment));

        return next(context);
    }

    private static void Apply(HttpContext http, bool isDevelopment)
    {
        var headers = http.Response.Headers;
        var path = http.Request.Path;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";

        // The API returns JSON only. The interactive API docs (Development only) need scripts and styles.
        var isDocsPage = isDevelopment && (path.StartsWithSegments("/swagger") || path.StartsWithSegments("/openapi"));
        if (!isDocsPage && !headers.ContainsKey("Content-Security-Policy"))
        {
            headers["Content-Security-Policy"] = ApiContentSecurityPolicy;
        }

        // API data is tenant-specific and possibly sensitive: never store it in browser or proxy caches.
        if (path.StartsWithSegments("/api") || path.StartsWithSegments("/health"))
        {
            headers["Cache-Control"] = "no-store";
            headers["Pragma"] = "no-cache";
        }
    }
}