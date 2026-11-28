namespace Seyal.Features.Common.Schema;

public class GlobalSchemaEndpoint : EndpointWithoutRequest<object>
{
    public override void Configure()
    {
        Get("system/schemas");
        AllowAnonymous(); // Clients fetch this on startup to render UI tables/filters
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await Send.OkAsync(SchemaRegistry.AllSchemas, ct);
    }
}