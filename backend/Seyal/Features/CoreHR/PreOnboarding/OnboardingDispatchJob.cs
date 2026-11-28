using Clerk.BackendAPI;
using Clerk.BackendAPI.Models.Components;
using Quartz;
using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Features.Notifications.Events;
using InvitationStatus = Seyal.Domain.Enums.InvitationStatus;
using Mode = FastEndpoints.Mode;

namespace Seyal.Features.CoreHR.PreOnboarding;

[DisallowConcurrentExecution]
public sealed class OnboardingDispatchJob(IServiceScopeFactory scopes,
                                          TimeProvider clock,
                                          ILogger<OnboardingDispatchJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        using var scope = scopes.CreateScope();
        var discovery = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;

        // Explicit cross-organization background discovery; all processing uses the selected organization's filters.
        var query = discovery.OnboardingDispatches.IgnoreQueryFilters().AsNoTracking()
                             .Where(x => x.CompletedAt == null && x.NextAttemptAt <= now);
        if (Guid.TryParse(context.MergedJobDataMap.GetString("OrganizationId"), out var organizationId))
            query = query.Where(x => x.OrganizationId == organizationId);
        var rows = await query.OrderBy(x => x.CreatedAt).Select(x => new { x.Id, x.OrganizationId }).Take(50)
                              .ToListAsync(cancellationToken);

        foreach (var row in rows)
        {
            try { await ProcessAsync(row.Id, row.OrganizationId, cancellationToken); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError("Onboarding dispatch {DispatchId} failed with {ErrorType}", row.Id, e.GetType().Name);
            }
        }
    }

    public async Task ProcessAsync(Guid id, Guid organizationId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"OnboardingDispatches\" WHERE \"Id\" = {id} AND \"OrganizationId\" = {organizationId} FOR UPDATE",
            ct);
        var record = await db.OnboardingDispatches.SingleAsync(x => x.Id == id, ct);

        if (record.CompletedAt.HasValue || record.NextAttemptAt > clock.GetUtcNow().UtcDateTime)
            return;

        var c = await db.CandidateOnboardings.SingleOrDefaultAsync(x => x.Id == record.CandidateOnboardingId, ct);

        if (c == null || c.Status == CandidateStatus.OfferRevoked)
        {
            record.CompletedAt = clock.GetUtcNow().UtcDateTime;
            record.ProtectedPayload = "";
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return;
        }

        if (!await db.Organizations.AnyAsync(x => x.Id == organizationId && x.Status == OrganizationStatus.Active, ct))
        {
            record.LastError = "OrganizationUnavailable";
            record.NextAttemptAt = clock.GetUtcNow().UtcDateTime.AddHours(1);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return;
        }

        if (!await BranchOperationalAccess.IsAllowedAsync(db, organizationId, c.BranchId!.Value, ct))
            return;

        record.Attempts++;

        try
        {
            if (record.Kind == OnboardingDispatchKind.ClerkInvitation)
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT 1 FROM \"Invitations\" WHERE \"Id\" = {c.InvitationId} AND \"OrganizationId\" = {organizationId} FOR UPDATE",
                    ct);
                var invitation = await db.Invitations.Include(x => x.RoleAssignments).Include(x => x.Supervisors)
                                         .SingleAsync(x => x.Id == c.InvitationId, ct);

                if (invitation.Status != InvitationStatus.Pending)
                {
                    record.CompletedAt = clock.GetUtcNow().UtcDateTime;
                    record.LastError = "InvitationUnavailable";
                    c.ConversionStatus = ConversionStatus.Failed;
                }
                else
                {
                    await OnboardingValidation.ValidateAsync(db, invitation, null, ct);
                    var clerk = scope.ServiceProvider.GetRequiredService<IClerkBackendApi>();
                    var provider = await FindAsync(clerk, invitation.Id, ct);

                    if (provider == null)
                    {
                        var result = await clerk.Invitations.CreateAsync(
                                         new()
                                         {
                                             EmailAddress = invitation.Email,
                                             PublicMetadata = new()
                                                 { ["seyal_invitation_id"] = invitation.Id.ToString() }
                                         });
                        provider = result.Invitation ??
                                   throw new InvalidOperationException("Missing provider invitation.");
                    }
                    invitation.Token = provider.Id;
                    invitation.ExpiresAt = provider.ExpiresAt.HasValue
                                               ? (provider.ExpiresAt.Value < 100000000000
                                                      ? DateTimeOffset.FromUnixTimeSeconds(provider.ExpiresAt.Value)
                                                      : DateTimeOffset.FromUnixTimeMilliseconds(
                                                          provider.ExpiresAt.Value)).UtcDateTime
                                               : clock.GetUtcNow().UtcDateTime.AddDays(7);
                    c.ConversionStatus = ConversionStatus.Completed;
                    c.Status = CandidateStatus.Onboarded;
                    c.OnboardedAt = clock.GetUtcNow().UtcDateTime;
                    c.MagicTokenHash = null;
                    c.TokenExpiresAt = null;
                    record.CompletedAt = clock.GetUtcNow().UtcDateTime;
                    record.LastError = null;
                }
            }
            else
            {
                // Pending letters have their protected portal URLs updated atomically when HR rotates a link.
                if (record.Kind == OnboardingDispatchKind.Joining &&
                    c.Handoff == null &&
                    !await scope.ServiceProvider.GetRequiredService<OnboardingStore>().VerifiedAsync(c, ct))
                {
                    record.CompletedAt = clock.GetUtcNow().UtcDateTime;
                    record.ProtectedPayload = "";
                    record.LastError = "VerificationRequired";
                    c.Status = CandidateStatus.UnderReview;
                }
                else
                {
                    var mail = scope.ServiceProvider.GetRequiredService<OnboardingDispatchService>().Read(record);
                    await scope.ServiceProvider.GetRequiredService<IOnboardingEmailQueue>().EnqueueAsync(mail, ct);
                    record.CompletedAt = clock.GetUtcNow().UtcDateTime;
                    record.ProtectedPayload = "";
                    record.LastError = null;
                }
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            record.LastError = e.GetType().Name;
            record.NextAttemptAt = clock.GetUtcNow().UtcDateTime
                                        .AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(6, record.Attempts))));
            if (record.Kind == OnboardingDispatchKind.ClerkInvitation)
                c.ConversionStatus = ConversionStatus.Failed;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await new InvitationCancelledEvent { OrganizationId = organizationId }.PublishAsync(
            Mode.WaitForNone,
            CancellationToken.None);

        if (record.Kind == OnboardingDispatchKind.ClerkInvitation && c.ConversionStatus == ConversionStatus.Completed)
        {
            await new EmployeeInvitedEvent
                {
                    OrganizationId = organizationId, BranchId = c.BranchId!.Value, Email = c.Email,
                    RoleIds = c.RoleAssignments.Select(x => x.RoleId).ToList(), InvitedById = c.CreatedByUserId,
                    EmployeeCode = c.CustomEmployeeCode
                }
                .PublishAsync(Mode.WaitForNone, CancellationToken.None);
        }
    }

    private static async Task<Invitation?> FindAsync(IClerkBackendApi clerk, Guid id, CancellationToken ct)
    {
        for (long offset = 0;; offset += 100)
        {
            ct.ThrowIfCancellationRequested();
            var result = await clerk.Invitations.ListAsync(new() { Limit = 100, Offset = offset });
            var list = result.InvitationList ??
                       throw new InvalidOperationException("Provider reconciliation returned no list.");
            var found = list.FirstOrDefault(x
                => x.PublicMetadata.TryGetValue("seyal_invitation_id", out var value) &&
                   value.ToString() == id.ToString());

            if (found != null)
                return found;
            if (list.Count < 100)
                return null;
        }
    }
}