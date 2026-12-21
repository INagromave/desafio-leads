using Leads.Domain.Leads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leads.Infrastructure.Persistence.Configurations;

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ToTable("Leads");

        builder.HasKey(lead => lead.Id);
        builder.Property(lead => lead.Id)
            .HasConversion(id => id.Value, value => new LeadId(value))
            .ValueGeneratedNever();

        // Value objects are complex types: columns on the Leads table, compared by value.
        builder.ComplexProperty(lead => lead.Contact, contact =>
        {
            contact.Property(c => c.FirstName).HasColumnName("ContactFirstName").HasMaxLength(100);
            contact.Property(c => c.LastName).HasColumnName("ContactLastName").HasMaxLength(100);
            contact.Property(c => c.PhoneNumber).HasColumnName("ContactPhoneNumber").HasMaxLength(30);
            contact.Property(c => c.Email).HasColumnName("ContactEmail").HasMaxLength(254);
        });

        builder.ComplexProperty(lead => lead.Suburb, suburb =>
        {
            suburb.Property(s => s.Name).HasColumnName("SuburbName").HasMaxLength(100);
            suburb.Property(s => s.Postcode).HasColumnName("SuburbPostcode").HasMaxLength(10);
        });

        builder.ComplexProperty(lead => lead.Price, price =>
        {
            price.Property(m => m.Amount).HasColumnName("PriceAmount").HasPrecision(18, 2);
            price.Property(m => m.Currency).HasColumnName("PriceCurrency").HasMaxLength(3).IsFixedLength();
        });

        builder.ComplexProperty(lead => lead.AcceptedPrice, price =>
        {
            price.Property(m => m.Amount).HasColumnName("AcceptedPriceAmount").HasPrecision(18, 2);
            price.Property(m => m.Currency).HasColumnName("AcceptedPriceCurrency").HasMaxLength(3).IsFixedLength();
        });

        builder.Property(lead => lead.Category).HasMaxLength(100);
        builder.Property(lead => lead.Description).HasMaxLength(2000);
        builder.Property(lead => lead.Status).HasConversion<string>().HasMaxLength(16);

        // Optimistic concurrency: two simultaneous decisions on the same lead cannot both win.
        builder.Property<byte[]>("Version").IsRowVersion();

        builder.HasIndex(lead => new { lead.Status, lead.CreatedAt });

        builder.Ignore(lead => lead.DomainEvents);
    }
}
