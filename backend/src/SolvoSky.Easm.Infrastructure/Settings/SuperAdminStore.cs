using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Settings;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Settings;

internal sealed class SuperAdminStore(EasmDbContext db) : ISuperAdminStore
{
    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.SuperAdmin)
            .OrderBy(u => u.DisplayName)
            .ThenBy(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<UserSession>> ListOpenSessionsAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.UserSessions.AsNoTracking()
            .Where(s => s.RevokedAt == null && s.ExpiresAt > now && db.Users.Any(u => u.Id == s.UserId && u.Role == UserRole.SuperAdmin))
            .ToListAsync(cancellationToken);

    public Task<bool> AnyOtherActiveAsync(Guid exceptUserId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Role == UserRole.SuperAdmin && u.Status == UserStatus.Active && u.Id != exceptUserId, cancellationToken);
}