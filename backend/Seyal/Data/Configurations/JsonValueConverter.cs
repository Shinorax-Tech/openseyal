using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Seyal.Data.Configurations;

public static class JsonConverterOptions
{
    public static readonly JsonSerializerOptions Default = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // The polymorphic attributes on CountryTaxData will automatically inject the "Country" discriminator
        WriteIndented = false
    };
}

/// <summary>
/// A generic EF Core ValueConverter that handles serializing/deserializing
/// polymorphic objects to/from JSON strings for storage in the database.
/// </summary>
public class JsonValueConverter<T>() : ValueConverter<T, string>(
    v => JsonSerializer.Serialize(v, JsonConverterOptions.Default),
    v => JsonSerializer.Deserialize<T>(v, JsonConverterOptions.Default)!)
    where T : class;

/// <summary>
/// A generic EF Core ValueComparer that handles comparing
/// polymorphic objects via JSON serialization.
/// </summary>
public class JsonValueComparer<T>() : ValueComparer<T>(
    (c1, c2) => JsonSerializer.Serialize(c1, JsonConverterOptions.Default) ==
                JsonSerializer.Serialize(c2, JsonConverterOptions.Default),
    c => JsonSerializer.Serialize(c, JsonConverterOptions.Default).GetHashCode(),
    c => JsonSerializer.Deserialize<T>(
        JsonSerializer.Serialize(c, JsonConverterOptions.Default),
        JsonConverterOptions.Default)!)
    where T : class;