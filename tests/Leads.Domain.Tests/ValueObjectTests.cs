using Leads.Domain.Leads;

namespace Leads.Domain.Tests;

public sealed class ValueObjectTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10.001)]
    public void Money_rejects_non_positive_or_sub_cent_amounts(decimal amount) =>
        Assert.True(Money.Create(amount).IsFailure);

    [Theory]
    [InlineData("usd")]
    [InlineData("US")]
    [InlineData("")]
    public void Money_rejects_invalid_currency(string currency) =>
        Assert.Equal(LeadErrors.InvalidCurrency, Money.Create(10m, currency).Error);

    [Fact]
    public void Money_compares_by_value() =>
        Assert.Equal(Money.Create(62m).Value, Money.Create(62.00m).Value);

    [Fact]
    public void Contact_full_name_falls_back_to_first_name()
    {
        Assert.Equal("Pete", Contact.Create("Pete", " ", "0412345678", "fake@mailinator.com").Value.FullName);
        Assert.Equal(
            "Chris Sanderson",
            Contact.Create("Chris", "Sanderson", "04987654321", "another.fake@hipmail.com").Value.FullName);
    }

    [Theory]
    [InlineData("", "0412345678", "a@b.com")]
    [InlineData("Bill", " ", "a@b.com")]
    [InlineData("Bill", "0412345678", "not-an-email")]
    [InlineData("Bill", "0412345678", "Bill <a@b.com>")]
    public void Contact_rejects_missing_or_invalid_data(string firstName, string phone, string email) =>
        Assert.True(Contact.Create(firstName, null, phone, email).IsFailure);

    [Fact]
    public void Lead_requires_category_and_description()
    {
        var contact = Contact.Create("Bill", null, "0412345678", "a@b.com").Value;
        var suburb = Suburb.Create("Yanderra", "2574").Value;
        var price = Money.Create(62m).Value;

        Assert.Equal(
            LeadErrors.CategoryRequired,
            Lead.Create(new LeadId(1), contact, suburb, " ", "x", price, LeadBuilder.CreatedAt).Error);
        Assert.Equal(
            LeadErrors.DescriptionRequired,
            Lead.Create(new LeadId(1), contact, suburb, "Painters", "", price, LeadBuilder.CreatedAt).Error);
    }

    [Fact]
    public void New_lead_starts_pending_and_without_events()
    {
        var lead = LeadBuilder.NewLead();

        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.Null(lead.DecidedAt);
        Assert.Empty(lead.DomainEvents);
    }
}
