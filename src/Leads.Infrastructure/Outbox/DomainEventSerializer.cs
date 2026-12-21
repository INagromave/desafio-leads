using System.Text.Json;
using System.Text.Json.Serialization;
using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Infrastructure.Outbox;

internal static class DomainEventSerializer
{
    // Closed list of known event types: a stored type name can never load an arbitrary type.
    private static readonly Dictionary<string, Type> KnownTypes = typeof(IDomainEvent).Assembly
        .GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IDomainEvent).IsAssignableFrom(type))
        .ToDictionary(type => type.Name, StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new LeadIdConverter(), new MoneyConverter() },
    };

    public static (string Type, string Content) Serialize(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var type = domainEvent.GetType();
        return (type.Name, JsonSerializer.Serialize(domainEvent, type, Options));
    }

    public static IDomainEvent Deserialize(string type, string content) =>
        KnownTypes.TryGetValue(type, out var eventType)
            ? (IDomainEvent)(JsonSerializer.Deserialize(content, eventType, Options)
                ?? throw new JsonException($"Outbox content for '{type}' is empty."))
            : throw new JsonException($"Unknown domain event type '{type}'.");

    private sealed class LeadIdConverter : JsonConverter<LeadId>
    {
        public override LeadId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetInt32());

        public override void Write(Utf8JsonWriter writer, LeadId value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(value.Value);
    }

    // Money has no public constructor: it is rebuilt through its factory, so its rules still apply.
    private sealed class MoneyConverter : JsonConverter<Money>
    {
        public override Money Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var dto = JsonSerializer.Deserialize<MoneyDto>(ref reader, options)
                ?? throw new JsonException("Money cannot be null.");
            var money = Money.Create(dto.Amount, dto.Currency);
            return money.IsSuccess ? money.Value : throw new JsonException(money.Error!.Description);
        }

        public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, new MoneyDto(value.Amount, value.Currency), options);

        private sealed record MoneyDto(decimal Amount, string Currency);
    }
}
