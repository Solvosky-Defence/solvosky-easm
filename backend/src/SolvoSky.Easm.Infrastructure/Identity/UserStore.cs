using System.Globalization;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Identity;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Identity;

internal sealed class UserStore(EasmDbContext db) : IUserStore
{
    public Task<bool> EmailExistsAsync(EmailAddress email, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Email == email.Value, cancellationToken);

    public Task<bool> AnySuperAdminAsync(CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Role == UserRole.SuperAdmin && u.Status != UserStatus.Disabled, cancellationToken);

    public void Add(User user) => db.Users.Add(user);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}

internal sealed class PlatformSettingsReader(EasmDbContext db) : IPlatformSettings
{
    public async Task<int> GetIntAsync(string key, int defaultValue, CancellationToken cancellationToken)
    {
        var value = await db.PlatformSettings
            .AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : defaultValue;
    }

    public async Task<bool> GetBoolAsync(string key, bool defaultValue, CancellationToken cancellationToken)
    {
        var value = await db.PlatformSettings
            .AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return bool.TryParse(value, out var parsed) ? parsed : defaultValue;
    }

    public async Task<string> GetStringAsync(string key, string defaultValue, CancellationToken cancellationToken)
    {
        var value = await db.PlatformSettings
            .AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);

        return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
    }
}