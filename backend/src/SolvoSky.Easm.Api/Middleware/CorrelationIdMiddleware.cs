using System.Text.RegularExpressions;

using Serilog.Context;

namespace SolvoSky.Easm.Api.Middleware;

/// <summary>
/// Reads or creates <c>X-Correlation-Id</c> (docs/foundation/04). The ID is used as TraceIdentifier,
/// returned on every response, added to every log line and to Problem Details as <c>traceId</c>.
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var supplied = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsValid(supplied) ? supplied : Guid.CreateVersion7().ToString();

        context.TraceIdentifier = correlationId;

        // OnStarting survives Response.Clear() in the exception handler, so error responses carry the header too.
        context.Response.OnStarting(static state =>
        {
            var (http, id) = ((HttpContext, string))state;
            http.Response.Headers[HeaderName] = id;
            return Task.CompletedTask;
        }, (context, correlationId));

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    public static bool IsValid(string? value) => !string.IsNullOrEmpty(value) && AllowedFormat().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedFormat();
}