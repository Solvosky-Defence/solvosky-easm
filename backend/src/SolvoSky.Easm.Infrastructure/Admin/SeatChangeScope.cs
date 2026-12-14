using Microsoft.EntityFrameworkCore.Storage;

using SolvoSky.Easm.Application.Admin;

namespace SolvoSky.Easm.Infrastructure.Admin;

/// <summary>The database transaction that holds an organisation's row lock during a seat change.</summary>
internal sealed class SeatChangeScope(IDbContextTransaction transaction) : ISeatChangeScope
{
    public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

    public ValueTask DisposeAsync() => transaction.DisposeAsync();
}