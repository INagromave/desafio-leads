using System.Globalization;
using Leads.Domain.Abstractions;

namespace Leads.Domain.Leads;

public sealed record Money
{
    public const string DefaultCurrency = "USD";

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>ISO 4217 code.</summary>
    public string Currency { get; }

    public static Result<Money> Create(decimal amount, string currency = DefaultCurrency)
    {
        if (amount <= 0)
        {
            return LeadErrors.PriceMustBePositive;
        }

        if (decimal.Round(amount, 2) != amount)
        {
            return LeadErrors.PriceWithMoreThanTwoDecimals;
        }

        if (currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
        {
            return LeadErrors.InvalidCurrency;
        }

        return new Money(amount, currency);
    }

    /// <summary>Applies a percentage discount, rounding half away from zero to cents.</summary>
    public Money DiscountBy(decimal percentage)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percentage);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percentage, 100m);

        var discounted = decimal.Round(Amount * (100m - percentage) / 100m, 2, MidpointRounding.AwayFromZero);
        return new Money(discounted, Currency);
    }

    public bool IsGreaterThan(decimal amount) => Amount > amount;

    public override string ToString() =>
        $"{Currency} {Amount.ToString("0.00", CultureInfo.InvariantCulture)}";
}
