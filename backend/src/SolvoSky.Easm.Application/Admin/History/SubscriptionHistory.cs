using FluentValidation;

using SolvoSky.Easm.Application.Common.Exceptions;

namespace SolvoSky.Easm.Application.Admin.History;

/// <summary>Date range of the subscription history (India days, sent by the CPanel as offsets).</summary>
public sealed class SubscriptionHistoryQuery
{
    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }
}

public sealed class SubscriptionHistoryQueryValidator : AbstractValidator<SubscriptionHistoryQuery>
{
    public SubscriptionHistoryQueryValidator()
    {
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null);
    }
}

/// <summary>Subscription history of one organisation, newest first, with "what changed" and "changed by".</summary>
public sealed class GetSubscriptionHistoryHandler(IAdminQueries queries, IAdminStore store)
{
    public async Task<IReadOnlyList<SubscriptionEventDto>> HandleAsync(Guid organizationId, SubscriptionHistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        await OrganizationChecks.LoadAsync(store, organizationId, cancellationToken);
        return await queries.GetSubscriptionHistoryAsync(organizationId, query.From, query.To, cancellationToken);
    }
}

/// <summary>
/// "Subscription on a date": the organisation's subscription as it was at the end of that day (India time) – the
/// latest history entry up to then. Not found when the organisation had no subscription yet on that day.
/// </summary>
public sealed class GetSubscriptionOnDateHandler(IAdminQueries queries, IAdminStore store)
{
    public async Task<SubscriptionEventDto> HandleAsync(Guid organizationId, DateOnly date, CancellationToken cancellationToken)
    {
        await OrganizationChecks.LoadAsync(store, organizationId, cancellationToken);
        var endOfDay = new DateTimeOffset(date.Year, date.Month, date.Day, 0, 0, 0, IstCalendar.Offset).AddDays(1).AddTicks(-1);
        var history = await queries.GetSubscriptionHistoryAsync(organizationId, null, endOfDay, cancellationToken);
        return history.Count > 0
            ? history[0]
            : throw new NotFoundException("subscription on this date");
    }
}