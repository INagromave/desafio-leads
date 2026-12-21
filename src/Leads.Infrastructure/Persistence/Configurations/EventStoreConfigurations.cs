using Leads.Infrastructure.EventStore;
using Leads.Infrastructure.ReadModel;
using Leads.Infrastructure.Subscriptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Leads.Infrastructure.Persistence.Configurations;

internal sealed class StoredEventConfiguration : IEntityTypeConfiguration<StoredEvent>
{
    public const string TableName = "EventStream";

    public void Configure(EntityTypeBuilder<StoredEvent> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(stored => stored.Position);
        builder.Property(stored => stored.Position).UseIdentityColumn();
        builder.Property(stored => stored.StreamId).HasMaxLength(100);
        builder.Property(stored => stored.Type).HasMaxLength(200);

        // One version per stream: two writers appending the same version cannot both commit.
        builder.HasIndex(stored => new { stored.StreamId, stored.Version }).IsUnique();
    }
}

internal sealed class LeadViewConfiguration : IEntityTypeConfiguration<LeadView>
{
    public void Configure(EntityTypeBuilder<LeadView> builder)
    {
        builder.ToTable("Leads");
        builder.HasKey(lead => lead.Id);
        builder.Property(lead => lead.Id).ValueGeneratedNever();
        builder.Property(lead => lead.ContactFirstName).HasMaxLength(100);
        builder.Property(lead => lead.ContactLastName).HasMaxLength(100);
        builder.Property(lead => lead.ContactPhoneNumber).HasMaxLength(30);
        builder.Property(lead => lead.ContactEmail).HasMaxLength(254);
        builder.Property(lead => lead.SuburbName).HasMaxLength(100);
        builder.Property(lead => lead.SuburbPostcode).HasMaxLength(10);
        builder.Property(lead => lead.Category).HasMaxLength(100);
        builder.Property(lead => lead.Description).HasMaxLength(2000);
        builder.Property(lead => lead.PriceAmount).HasPrecision(18, 2);
        builder.Property(lead => lead.PriceCurrency).HasMaxLength(3).IsFixedLength();
        builder.Property(lead => lead.AcceptedPriceAmount).HasPrecision(18, 2);
        builder.Property(lead => lead.AcceptedPriceCurrency).HasMaxLength(3).IsFixedLength();
        builder.Property(lead => lead.Status).HasMaxLength(16);

        // Each tab lists one status, newest first.
        builder.HasIndex(lead => new { lead.Status, lead.CreatedAt });
    }
}

internal sealed class SubscriptionCheckpointConfiguration : IEntityTypeConfiguration<SubscriptionCheckpoint>
{
    public void Configure(EntityTypeBuilder<SubscriptionCheckpoint> builder)
    {
        builder.ToTable("SubscriptionCheckpoints");
        builder.HasKey(checkpoint => checkpoint.Name);
        builder.Property(checkpoint => checkpoint.Name).HasMaxLength(100);
        builder.Property(checkpoint => checkpoint.LastError).HasMaxLength(2000);
    }
}

internal sealed class ParkedEventConfiguration : IEntityTypeConfiguration<ParkedEvent>
{
    public void Configure(EntityTypeBuilder<ParkedEvent> builder)
    {
        builder.ToTable("ParkedEvents");
        builder.HasKey(parked => parked.Id);
        builder.Property(parked => parked.Subscription).HasMaxLength(100);
        builder.Property(parked => parked.Error).HasMaxLength(2000);
    }
}
