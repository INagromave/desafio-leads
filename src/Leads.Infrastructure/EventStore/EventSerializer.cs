using System.Text.Json;
using System.Text.Json.Serialization;
using Leads.Domain.Abstractions;
using Leads.Domain.Leads;

namespace Leads.Infrastructure.EventStore;

internal static class EventSerializer
{
    // Closed list of known event types: a stored type name can never load an arbitrary type.
    private static readonly Dictionary<string, Type> KnownTypes = typeof(IDomainEvent).Assembly
        .GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IDomainEvent).IsAssignableFrom(type))
        .ToDictionary(type => type.Name, StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new LeadIdConverter(),
            new ValueObjectConverter<Money, MoneyDto>(
                money => new MoneyDto(money.Amount, money.Currency),
                dto => Money.Create(dto.Amount, dto.Currency)),
            new ValueObjectConverter<Contact, ContactDto>(
                contact => new ContactDto(contact.FirstName, contact.LastName, contact.PhoneNumber, contact.Email),
                dto => Contact.Create(dto.FirstName, dto.LastName, dto.PhoneNumber, dto.Email)),
            new ValueObjectConverter<Suburb, SuburbDto>(
                suburb => new SuburbDto(suburb.Name, suburb.Postcode),
                dto => Suburb.Create(dto.Name, dto.Postcode)),
        },
    };

    public static (string Type, string Payload) Serialize(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var type = domainEvent.GetType();
        return (type.Name, JsonSerializer.Serialize(domainEvent, type, Options));
    }

    public static IDomainEvent Deserialize(StoredEvent stored)
    {
        ArgumentNullException.ThrowIfNull(stored);

        return KnownTypes.TryGetValue(stored.Type, out var eventType)
            ? (IDomainEvent)(JsonSerializer.Deserialize(stored.Payload, eventType, Options)
                ?? throw new JsonException($"Event {stored.Position} ({stored.Type}) has an empty payload."))
            : throw new JsonException($"Event {stored.Position} has an unknown type '{stored.Type}'.");
    }

    private sealed class LeadIdConverter : JsonConverter<LeadId>
    {
        public override LeadId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetInt32());

        public override void Write(Utf8JsonWriter writer, LeadId value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(value.Value);
    }

    // Value objects have no public constructor: they are rebuilt through their factories.
    private sealed class ValueObjectConverter<TValue, TDto>(Func<TValue, TDto> toDto, Func<TDto, Result<TValue>> fromDto)
        : JsonConverter<TValue>
    {
        public override TValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var dto = JsonSerializer.Deserialize<TDto>(ref reader, options)
                ?? throw new JsonException($"{typeof(TValue).Name} cannot be null.");
            var result = fromDto(dto);
            return result.IsSuccess ? result.Value : throw new JsonException(result.Error!.Description);
        }

        public override void Write(Utf8JsonWriter writer, TValue value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, toDto(value), options);
    }

    private sealed record MoneyDto(decimal Amount, string Currency);

    private sealed record ContactDto(string FirstName, string? LastName, string PhoneNumber, string Email);

    private sealed record SuburbDto(string Name, string Postcode);
}
