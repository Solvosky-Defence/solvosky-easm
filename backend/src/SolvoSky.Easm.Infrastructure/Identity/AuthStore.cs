using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.Authentication;
using SolvoSky.Easm.Domain.Audit;
using SolvoSky.Easm.Domain.Identity;
using SolvoSky.Easm.Domain.Tenancy;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.Identity;

internal sealed class AuthStore(EasmDbContext db) : IAuthStore
{
    public Task<User?> FindUserByEmailAsync(string normalisedEmail, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(u => u.Email == normalisedEmail, cancellationToken);

    public Task<User?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public async Task<bool> IsOrganizationActiveAsync(Guid? organizationId, CancellationToken cancellationToken) =>
        organizationId is null
        || await db.Organizations.AnyAsync(o => o.Id == organizationId && o.Status == OrganizationStatus.Active, cancellationToken);

    public async Task<string?> GetOrganizationNameAsync(Guid? organizationId, CancellationToken cancellationToken) =>
        organizationId is null
            ? null
            : await db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).SingleOrDefaultAsync(cancellationToken);

    public void AddSession(UserSession session) => db.UserSessions.Add(session);

    public void AddRefreshToken(RefreshToken token) => db.RefreshTokens.Add(token);

    public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public Task<UserSession?> FindSessionAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.UserSessions.SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken);

    public async Task<SessionState?> GetSessionStateAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        // One indexed query per request: session + user status/stamp + organisation status.
        var row = await (
                from session in db.UserSessions.AsNoTracking()
                join user in db.Users.AsNoTracking() on session.UserId equals user.Id
                where session.Id == sessionId
                select new
                {
                    Session = session,
                    user.Status,
                    user.SecurityStamp,
                    OrganizationActive = user.OrganizationId == null
                        || db.Organizations.Any(o => o.Id == user.OrganizationId && o.Status == OrganizationStatus.Active),
                })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : new SessionState(row.Session, row.Status, row.SecurityStamp, row.OrganizationActive);
    }

    public Task TouchSessionAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.UserSessions
            .Where(s => s.Id == sessionId && s.LastSeenAt < now)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.LastSeenAt, now), cancellationToken);

    public async Task ReplaceRecoveryCodesAsync(Guid userId, IEnumerable<RecoveryCode> codes, CancellationToken cancellationToken)
    {
        await db.RecoveryCodes.Where(c => c.UserId == userId && c.UsedAt == null).ExecuteDeleteAsync(cancellationToken);
        db.RecoveryCodes.AddRange(codes);
    }

    public Task<RecoveryCode?> FindUnusedRecoveryCodeAsync(Guid userId, string codeHash, CancellationToken cancellationToken) =>
        db.RecoveryCodes.SingleOrDefaultAsync(c => c.UserId == userId && c.CodeHash == codeHash && c.UsedAt == null, cancellationToken);

    public Task<PasswordResetToken?> FindPasswordResetTokenAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.PasswordResetTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task InvalidatePasswordResetTokensAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open = await db.PasswordResetTokens.Where(t => t.UserId == userId && t.UsedAt == null).ToListAsync(cancellationToken);
        foreach (var token in open)
        {
            token.MarkUsed(now);
        }
    }

    public void AddAudit(AuditEntry entry) => db.AuditEntries.Add(entry);

    public Task<EmailOtp?> FindLatestEmailOtpAsync(Guid userId, CancellationToken cancellationToken) =>
        db.EmailOtps.Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt).FirstOrDefaultAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}