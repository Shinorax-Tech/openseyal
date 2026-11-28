using Svix;

namespace Seyal.Infrastructure.Authentication;

public interface IWebhookVerifier
{
    void Verify(string payload, string secret, IHeaderDictionary headers);
}

public class SvixWebhookVerifier : IWebhookVerifier
{
    public void Verify(string payload, string secret, IHeaderDictionary headers)
    {
        var svix = new Webhook(secret);
        svix.Verify(payload, headerName => headers[headerName!].ToString());
    }
}