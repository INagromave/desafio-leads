using System.Globalization;
using FluentValidation;

namespace Leads.Application.Features.Leads;

/// <param name="NextCursor">Send it back to get the next page; null on the last one.</param>
public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);

public interface IPagedQuery
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 100;

    string? Cursor { get; }

    int Limit { get; }
}

/// <summary>
/// The last lead of a page (newest first, Id breaks ties). Unlike an offset, it neither skips nor
/// repeats leads when some leave the list between two pages, and every page costs the same.
/// </summary>
public readonly record struct LeadCursor(DateTimeOffset CreatedAt, int Id)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{CreatedAt.UtcTicks}-{Id}");

    public static LeadCursor? ParseOrNull(string? text) =>
        text?.Split('-') is [var ticksText, var idText]
        && long.TryParse(ticksText, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
        && ticks <= DateTimeOffset.MaxValue.UtcTicks
        && int.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? new LeadCursor(new DateTimeOffset(ticks, TimeSpan.Zero), id)
            : null;
}

internal abstract class PagedQueryValidator<TQuery> : AbstractValidator<TQuery>
    where TQuery : IPagedQuery
{
    protected PagedQueryValidator()
    {
        RuleFor(query => query.Limit).InclusiveBetween(1, IPagedQuery.MaxLimit);
        RuleFor(query => query.Cursor)
            .Must(cursor => LeadCursor.ParseOrNull(cursor) is not null)
            .WithMessage("'Cursor' is not valid.")
            .When(query => query.Cursor is not null);
    }
}
