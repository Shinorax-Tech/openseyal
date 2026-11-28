using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.Common;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed record CandidatePortalIdentity(Guid CandidateId, Guid OrganizationId, string TokenHash);

public sealed class CandidatePortalAccess(IConfiguration configuration, TimeProvider clock)
{
    public static string Hash(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static void ValidateDays(int days)
    {
        if (days is < 1 or > 30)
            throw new ApiException(400, "Validity must be between 1 and 30 days.");
    }

    public string Generate(CandidateOnboarding candidate, int days)
    {
        ValidateDays(days);
        var token = candidate.OrganizationId.ToString("N") +
                    "." +
                    Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        candidate.MagicTokenHash = Hash(token);
        candidate.TokenExpiresAt = clock.GetUtcNow().UtcDateTime.AddDays(days);

        return Url(token);
    }

    public string Url(string token)
    {
        var configured = configuration["Onboarding:PortalUrl"];

        if (!Uri.TryCreate(configured, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "https" && !(uri.IsLoopback && uri.Scheme == "http")) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ApiException(
                409,
                "Configure Onboarding:PortalUrl as an HTTPS candidate portal URL (HTTP is allowed for localhost).");
        }

        return uri.AbsoluteUri + "?token=" + Uri.EscapeDataString(token);
    }

    public static CandidatePortalIdentity Identity(HttpContext context)
        => context.Items[typeof(CandidatePortalIdentity)] as CandidatePortalIdentity ??
           throw new ApiException(401, "Invalid candidate access.");
}

// Runs before endpoint idempotency, including cache replay. The locator never authorizes access.
public sealed class CandidatePortalMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, AppDbContext db, TimeProvider clock)
    {
        var path = context.Request.Path.Value ?? "";

        if (!path.Equals("/api/v1/onboarding/portal", StringComparison.OrdinalIgnoreCase) &&
            !path.StartsWith("/api/v1/onboarding/portal/", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);

            return;
        }
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        var header = context.Request.Headers["X-Candidate-Token"].ToString();
        var query = context.Request.Query["token"].ToString();
        var token = string.IsNullOrEmpty(header) ? query : header;

        // Remove query credentials before downstream telemetry/logging and cache key construction.
        context.Request.QueryString = QueryString.Create(
            context.Request.Query.Where(x => !string.Equals(x.Key, "token", StringComparison.OrdinalIgnoreCase))
                   .SelectMany(x => x.Value.Select(v => new KeyValuePair<string, string?>(x.Key, v))));

        if ((!string.IsNullOrEmpty(header) && !string.IsNullOrEmpty(query) && header != query) ||
            token.Length != 97 ||
            token[32] != '.' ||
            !Guid.TryParseExact(token[..32], "N", out var organization))
        {
            await ApiProblems.WriteAsync(context, 401, "Invalid or expired candidate link.");

            return;
        }
        context.User = new(new ClaimsIdentity());
        db.CurrentOrganizationId = organization;
        var hash = CandidatePortalAccess.Hash(token);
        var now = clock.GetUtcNow().UtcDateTime;
        var id = await db.CandidateOnboardings.AsNoTracking().Where(x
                             => x.MagicTokenHash == hash &&
                                x.TokenExpiresAt > now &&
                                x.Status != CandidateStatus.Draft &&
                                x.Status != CandidateStatus.OfferRevoked &&
                                x.Status != CandidateStatus.Onboarded &&
                                x.ConversionStatus == ConversionStatus.None)
                         .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(context.RequestAborted);

        if (!id.HasValue ||
            !await db.Organizations.AnyAsync(
                 x => x.Id == organization && x.Status == OrganizationStatus.Active,
                 context.RequestAborted))
        {
            await ApiProblems.WriteAsync(context, 401, "Invalid or expired candidate link.");

            return;
        }
        context.Items[typeof(CandidatePortalIdentity)] = new CandidatePortalIdentity(id.Value, organization, hash);
        context.Request.Headers["X-Candidate-Cache-Scope"] = hash;
        await next(context);
    }
}