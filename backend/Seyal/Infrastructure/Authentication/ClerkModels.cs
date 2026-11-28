using System.Text.Json.Serialization;

namespace Seyal.Infrastructure.Authentication;

#region Incoming Webhook Models (Svix Payloads)

public record ClerkWebhookEvent
{
    [JsonPropertyName("data")]
    public required ClerkWebhookData Data { get; init; }

    [JsonPropertyName("object")]
    public required string Object { get; init; } // "event"

    [JsonPropertyName("type")]
    public required string Type { get; init; } // e.g., "user.created", "user.deleted"
}

public record ClerkWebhookData
{
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("primary_email_address_id")]
    public string? PrimaryEmailAddressId { get; init; }

    [JsonPropertyName("first_name")]
    public string? FirstName { get; init; }

    [JsonPropertyName("last_name")]
    public string? LastName { get; init; }

    [JsonPropertyName("email_addresses")]
    public List<ClerkEmailAddress> EmailAddresses { get; init; } = [];

    [JsonPropertyName("public_metadata")]
    public Dictionary<string, object>? PublicMetadata { get; init; }

    [JsonPropertyName("deleted")]
    public bool? Deleted { get; init; }
}

public record ClerkEmailAddress
{
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    [JsonPropertyName("email_address")]
    public required string EmailAddress { get; init; }

    [JsonPropertyName("verification")]
    public ClerkEmailVerification? Verification { get; init; }
}

public record ClerkEmailVerification
{
    [JsonPropertyName("status")]
    public string? Status { get; init; }
}

#endregion