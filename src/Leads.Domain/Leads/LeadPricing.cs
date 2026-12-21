namespace Leads.Domain.Leads;

/// <summary>Pricing rule applied when a lead is accepted.</summary>
public static class LeadPricing
{
    /// <summary>Leads priced strictly above this amount get the discount; 500.00 itself does not.</summary>
    public const decimal DiscountThreshold = 500m;

    public const decimal DiscountPercentage = 10m;

    public static Money PriceOnAcceptance(Money price)
    {
        ArgumentNullException.ThrowIfNull(price);

        return price.IsGreaterThan(DiscountThreshold) ? price.DiscountBy(DiscountPercentage) : price;
    }
}
