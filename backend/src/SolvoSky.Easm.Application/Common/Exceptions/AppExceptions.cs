namespace SolvoSky.Easm.Application.Common.Exceptions;

// Application exceptions are mapped to HTTP Problem Details by the API (docs/foundation/05-error-handling.md).
// Messages must be safe to show to users: never include secrets, internal IDs of other tenants or raw input.

/// <summary>Base class for expected, user-facing application errors.</summary>
public abstract class AppException : Exception
{
    protected AppException(string code, string title, string message)
        : base(message)
    {
        Code = code;
        Title = title;
    }

    /// <summary>Stable machine-readable code (snake_case) the frontend can switch on.</summary>
    public string Code { get; }

    /// <summary>Short, human-readable summary.</summary>
    public string Title { get; }
}

/// <summary>404 – the resource does not exist or belongs to another organisation (never reveal which).</summary>
public sealed class NotFoundException : AppException
{
    public NotFoundException(string resourceName)
        : base("not_found", "Resource not found", $"The requested {resourceName} was not found.")
    {
    }
}

/// <summary>403 – signed in but not allowed (role, disabled module, …).</summary>
public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message = "You do not have permission to perform this action.")
        : base("forbidden", "Access denied", message)
    {
    }

    /// <summary>A specific reason the client can act on, e.g. <c>module_disabled</c> or <c>organization_required</c>.</summary>
    public ForbiddenException(string code, string message)
        : base(code, "Access denied", message)
    {
    }
}

/// <summary>409 – duplicate or concurrency conflict.</summary>
public sealed class ConflictException : AppException
{
    public ConflictException(string code, string message)
        : base(code, "Conflict", message)
    {
    }
}

/// <summary>422 – valid input but a business rule is violated (e.g. identifier allowance reached).</summary>
public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string code, string title, string message)
        : base(code, title, message)
    {
    }
}