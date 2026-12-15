using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using SolvoSky.Easm.Application.WatchList;
using SolvoSky.Easm.Application.Workspace;
using SolvoSky.Easm.Domain.Scope;
using SolvoSky.Easm.Infrastructure.Admin;
using SolvoSky.Easm.Infrastructure.Persistence;

namespace SolvoSky.Easm.Infrastructure.WatchList;

/// <summary>Filters and row shape of the Watch List identifiers, shared by the list, the detail and the export.</summary>
internal static class WatchListIdentifiers
{
    public static IQueryable<Identifier> Filter(IQueryable<Identifier> source, string? type, string? group, VerificationStatus? status, string? search)
    {
        if (!string.IsNullOrWhiteSpace(type))
        {
            var code = type.Trim();
            source = source.Where(i => i.TypeCode == code);
        }

        if (!string.IsNullOrWhiteSpace(group))
        {
            var codes = WatchListGroups.TypesOf(group).ToList();
            source = source.Where(i => codes.Contains(i.TypeCode));
        }

        if (status is { } wanted)
        {
            source = source.Where(i => i.Status == wanted);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = Like.Contains(search);
            source = source.Where(i => EF.Functions.ILike(i.Value, pattern, Like.EscapeCharacter));
        }

        return source;
    }

    /// <summary>The row without counts (see <see cref="WatchListCounting"/>).</summary>
    public static Expression<Func<Identifier, WatchListItemDto>> Row(EasmDbContext db) =>
        i => new WatchListItemDto(
            i.Id,
            i.TypeCode,
            db.IdentifierTypes.Where(t => t.Code == i.TypeCode).Select(t => t.Name).FirstOrDefault() ?? i.TypeCode,
            i.Value,
            i.Status,
            i.CreatedAt,
            i.ReviewedAt,
            i.LastScannedAt,
            null,
            null,
            null);
}