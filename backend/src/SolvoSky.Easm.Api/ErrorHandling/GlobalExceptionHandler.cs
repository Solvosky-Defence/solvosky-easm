using FluentValidation;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Application.Common.Exceptions;

namespace SolvoSky.Easm.Api.ErrorHandling;

/// <summary>
/// Turns exceptions into RFC 9457 Problem Details (docs/foundation/05). Expected errors keep their safe
/// message; unexpected errors return a generic 500 – never a stack trace outside Development.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Request was cancelled by the client.");
            httpContext.Response.StatusCode = 499;
            return true;
        }

        var error = Map(exception);
        Log(error.Status, exception);

        ProblemDetails problem = error.Errors is null
            ? new ProblemDetails()
            : new HttpValidationProblemDetails(error.Errors);

        problem.Status = error.Status;
        problem.Title = error.Title;
        problem.Detail = error.Detail;
        problem.Type = ProblemCodes.TypeUri(error.Code);
        problem.Instance = httpContext.Request.Path;
        problem.Extensions["code"] = error.Code;

        if (environment.IsDevelopment() && error.Status >= 500)
        {
            problem.Extensions["exception"] = exception.ToString();
        }

        httpContext.Response.StatusCode = error.Status;

        var written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });

        if (!written)
        {
            await httpContext.Response.WriteAsync(error.Title, cancellationToken);
        }

        return true;
    }

    private static ErrorInfo Map(Exception exception) => exception switch
    {
        ValidationException validation => new ErrorInfo(
            StatusCodes.Status400BadRequest,
            "Validation failed",
            "One or more fields are invalid.",
            ProblemCodes.ValidationFailed,
            validation.Errors
                .GroupBy(e => ProblemCodes.ToFieldName(e.PropertyName), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray(), StringComparer.Ordinal)),
        AuthenticationFailedException e => new ErrorInfo(StatusCodes.Status401Unauthorized, e.Title, e.Message, e.Code, null),
        NotFoundException e => new ErrorInfo(StatusCodes.Status404NotFound, e.Title, e.Message, e.Code, null),
        ForbiddenException e => new ErrorInfo(StatusCodes.Status403Forbidden, e.Title, e.Message, e.Code, null),
        ConflictException e => new ErrorInfo(StatusCodes.Status409Conflict, e.Title, e.Message, e.Code, null),
        BusinessRuleException e => new ErrorInfo(StatusCodes.Status422UnprocessableEntity, e.Title, e.Message, e.Code, null),

        // Someone else changed the row since it was read (xmin concurrency token).
        DbUpdateConcurrencyException => new ErrorInfo(
            StatusCodes.Status409Conflict,
            "Conflict",
            "The record was changed by someone else. Reload and try again.",
            ProblemCodes.ConcurrencyConflict,
            null),

        // A unique index caught a duplicate that slipped past the handler's check (two requests at once).
        // Constraint and table names are never returned to the client.
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => new ErrorInfo(
            StatusCodes.Status409Conflict,
            "Conflict",
            "This record already exists.",
            ProblemCodes.Duplicate,
            null),
        BadHttpRequestException e => new ErrorInfo(
            e.StatusCode,
            "Bad request",
            "The request could not be processed.",
            ProblemCodes.FromStatus(e.StatusCode),
            null),
        _ => new ErrorInfo(StatusCodes.Status500InternalServerError, "An unexpected error occurred.", null, ProblemCodes.InternalError, null),
    };

    private void Log(int status, Exception exception)
    {
        if (status >= 500)
        {
            logger.LogError(exception, "Unhandled exception");
        }
        else
        {
            // Expected errors: no stack trace, no exception message (may contain user input).
            logger.LogInformation("Request failed with {StatusCode} ({ExceptionType})", status, exception.GetType().Name);
        }
    }

    private sealed record ErrorInfo(int Status, string Title, string? Detail, string Code, IDictionary<string, string[]>? Errors);
}