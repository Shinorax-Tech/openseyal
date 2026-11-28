namespace Seyal.Features.Notifications.Push;

public class VapidPublicKeyResponse
{
    public string PublicKey { get; set; } = string.Empty;
}

public class GetVapidPublicKeyEndpoint(IConfiguration config) : EndpointWithoutRequest<VapidPublicKeyResponse>
{
    public override void Configure()
    {
        Get("vapid-public-key");
        Group<PushGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var publicKey = config["WebPush:PublicKey"];

        if (string.IsNullOrEmpty(publicKey))
            throw new ApiException(500, "Push notifications are not configured on the server.");

        await Send.OkAsync(new() { PublicKey = publicKey }, ct);
    }
}