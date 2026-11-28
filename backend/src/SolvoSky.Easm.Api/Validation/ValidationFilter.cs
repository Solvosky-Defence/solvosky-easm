using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Mvc.Filters;

namespace SolvoSky.Easm.Api.Validation;

/// <summary>
/// Runs the FluentValidation validator of every action argument before the action executes
/// (docs/foundation/07). Failures throw <see cref="ValidationException"/>, which the global exception handler
/// turns into a 400 Problem Details response with field errors.
/// </summary>
public sealed class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var failures = new List<ValidationFailure>();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            failures.AddRange(result.Errors);
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        await next();
    }
}