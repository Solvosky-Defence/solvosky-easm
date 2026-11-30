using FluentValidation;

using SolvoSky.Easm.Application.Common.Exceptions;
using SolvoSky.Easm.Application.Identity;

namespace SolvoSky.Easm.Api.Commands;

/// <summary>
/// One-time operator command (B14, SEC-AUTH-11): creates a Super Admin account in "pending invitation" state.
/// There is no default administrator and no password in code or configuration.
///
/// <code>
/// dotnet run --project src/SolvoSky.Easm.Api -- create-super-admin --email admin@example.com --name "Jane Doe"
/// dotnet run --project src/SolvoSky.Easm.Api -- create-super-admin --email second@example.com --name "Second" --additional
/// </code>
///
/// The temporary password is printed once to this console only (never logged). It expires after
/// <c>invitation.expiry-hours</c>; first sign-in forces a new password and MFA enrolment.
/// </summary>
internal static class CreateSuperAdminCliCommand
{
    public const string Name = "create-super-admin";

    public static bool IsRequested(string[] args) => args.Length > 0 && args[0] == Name;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        var email = OptionValue(args, "--email");
        var name = OptionValue(args, "--name");
        var additional = args.Contains("--additional", StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name))
        {
            await Console.Error.WriteLineAsync($"Usage: {Name} --email <email> --name \"<full name>\" [--additional]");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<CreateSuperAdminHandler>();

        try
        {
            var result = await handler.HandleAsync(new CreateSuperAdminCommand(email, name, additional), CancellationToken.None);

            // Plain console output on purpose: the temporary password must not reach the log pipeline.
            Console.WriteLine();
            Console.WriteLine("Super Admin account created (status: pending invitation).");
            Console.WriteLine($"  User ID            : {result.UserId}");
            Console.WriteLine($"  Temporary password : {result.TemporaryPassword}");
            Console.WriteLine($"  Expires (UTC)      : {result.ExpiresAt:yyyy-MM-dd HH:mm}");
            Console.WriteLine();
            Console.WriteLine("Give the temporary password to the person through a secure channel. It works once:");
            Console.WriteLine("at first sign-in they must set their own password and enrol an authenticator app.");
            Console.WriteLine("Clear this console / terminal history afterwards.");
            return 0;
        }
        catch (ValidationException ex)
        {
            foreach (var error in ex.Errors)
            {
                await Console.Error.WriteLineAsync($"{error.PropertyName}: {error.ErrorMessage}");
            }

            return 2;
        }
        catch (AppException ex)
        {
            await Console.Error.WriteLineAsync(ex.Message);
            return 1;
        }
    }

    private static string? OptionValue(string[] args, string option)
    {
        var index = Array.IndexOf(args, option);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}