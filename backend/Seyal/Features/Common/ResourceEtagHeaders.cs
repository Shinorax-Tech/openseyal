using System.Collections.Concurrent;

namespace Seyal.Features.Common;

/// <summary>Expose a single resource's concurrency token before FastEndpoints writes its response.</summary>
public static class ResourceEtagHeaders
{
    private static readonly ConcurrentDictionary<Type, Func<object, string?>> _tokenReaders = new();

    public static void Apply(HttpResponse response, object? resource)
    {
        if (response.StatusCode is not (StatusCodes.Status200OK or StatusCodes.Status201Created) ||
            resource is null ||
            response.HasStarted ||
            response.Headers.ContainsKey("ETag"))
            return;

        var token = _tokenReaders.GetOrAdd(resource.GetType(), CreateTokenReader)(resource);
        if (!string.IsNullOrWhiteSpace(token))
            response.Headers.ETag = ConcurrencyTokenHelper.ToHeader(token);
    }

    private static Func<object, string?> CreateTokenReader(Type responseType)
    {
        var property = responseType.GetProperty("ConcurrencyToken", BindingFlags.Instance | BindingFlags.Public);

        if (property?.PropertyType != typeof(string) ||
            property.GetMethod?.IsPublic != true ||
            property.GetIndexParameters().Length != 0)
            return _ => null;

        return response => (string?)property.GetValue(response);
    }
}