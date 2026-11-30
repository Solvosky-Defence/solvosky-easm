using System.Text.Json;

namespace SolvoSky.Easm.Api.ErrorHandling;

/// <summary>Stable error codes and helpers for Problem Details responses (docs/foundation/05).</summary>
internal static class ProblemCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string NotAcceptable = "not_acceptable";
    public const string Conflict = "conflict";
    public const string ConcurrencyConflict = "concurrency_conflict";
    public const string Duplicate = "duplicate";
    public const string PayloadTooLarge = "payload_too_large";
    public const string UnsupportedMediaType = "unsupported_media_type";
    public const string RateLimited = "rate_limited";
    public const string BadRequest = "bad_request";
    public const string InternalError = "internal_error";

    public static string FromStatus(int status) => status switch
    {
        400 => BadRequest,
        401 => Unauthorized,
        403 => Forbidden,
        404 => NotFound,
        405 => MethodNotAllowed,
        406 => NotAcceptable,
        409 => Conflict,
        413 => PayloadTooLarge,
        415 => UnsupportedMediaType,
        429 => RateLimited,
        >= 500 => InternalError,
        _ => $"http_{status}",
    };

    public static string TypeUri(string code) => $"https://docs.solvosky.local/errors/{code.Replace('_', '-')}";

    /// <summary>Converts <c>Items[0].DomainName</c> to <c>items[0].domainName</c> for JSON clients.</summary>
    public static string ToFieldName(string? propertyName) =>
        string.IsNullOrEmpty(propertyName)
            ? string.Empty
            : string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}