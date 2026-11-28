using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.Notifications.Jobs;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed record OnboardingMail(string To, string Name, string Subject, string Body);

public interface IOnboardingEmailQueue
{
    Task EnqueueAsync(OnboardingMail mail, CancellationToken ct);
}

public sealed class OnboardingEmailQueue : IOnboardingEmailQueue
{
    public async Task EnqueueAsync(OnboardingMail mail, CancellationToken ct)
        => await new SendEmailCommand
                   { ToEmail = mail.To, ToName = mail.Name, Subject = mail.Subject, Body = mail.Body }
               .QueueJobAsync(ct: ct);
}

public sealed class OnboardingDispatchService(AppDbContext db, IDataProtectionProvider protection, TimeProvider clock)
{
    private readonly IDataProtector _protector = protection.CreateProtector("Seyal.Onboarding.Dispatch.v1");

    public OnboardingDispatch Stage(CandidateOnboarding c,
                                    OnboardingDispatchKind kind,
                                    LetterPreviewResponse? letter = null)
    {
        var record = new OnboardingDispatch
        {
            OrganizationId = c.OrganizationId, CandidateOnboardingId = c.Id, Kind = kind,
            NextAttemptAt = clock.GetUtcNow().UtcDateTime,
            ProtectedPayload = letter == null
                                   ? ""
                                   : _protector.Protect(
                                       JsonSerializer.Serialize(
                                           new OnboardingMail(
                                               c.Email,
                                               c.FirstName + " " + c.LastName,
                                               letter.Subject,
                                               letter.Body)))
        };
        db.OnboardingDispatches.Add(record);

        return record;
    }

    public async Task RefreshPendingLinksAsync(CandidateOnboarding c, string url, CancellationToken ct)
    {
        var token = Uri.UnescapeDataString(new Uri(url).Query[7..]);

        foreach (var record in await db.OnboardingDispatches.Where(x
                                   => x.CandidateOnboardingId == c.Id &&
                                      x.CompletedAt == null &&
                                      x.Kind != OnboardingDispatchKind.ClerkInvitation).ToListAsync(ct))
        {
            var mail = Read(record);
            var body = Regex.Replace(mail.Body, @"(?<=token=)[a-fA-F0-9]{32}\.[a-fA-F0-9]{64}", token);
            record.ProtectedPayload = _protector.Protect(
                JsonSerializer.Serialize(
                    mail with
                    {
                        Body = body,
                        Subject = Regex.Replace(mail.Subject, @"(?<=token=)[a-fA-F0-9]{32}\.[a-fA-F0-9]{64}", token)
                    }));
        }
    }

    public OnboardingMail Read(OnboardingDispatch record)
        => JsonSerializer.Deserialize<OnboardingMail>(_protector.Unprotect(record.ProtectedPayload))!;
}