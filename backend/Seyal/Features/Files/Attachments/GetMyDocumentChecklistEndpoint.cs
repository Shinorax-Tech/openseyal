using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Files.Attachments;

public sealed class GetMyDocumentChecklistEndpoint(AppDbContext db,
                                                   ICurrentUserService user,
                                                   IEmployeeAssignmentService assignments)
    : EndpointWithoutRequest<List<EmployeeDocumentChecklistItem>>
{
    public override void Configure()
    {
        Get("employees/me/document-checklist");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var items = await EmployeeDocumentChecklist.LoadAsync(db, user, assignments, user.EmployeeId!.Value, ct);
        await FileActionAccess.PopulateAsync(
            db,
            user,
            items.Where(i => i.CurrentUpload != null).Select(i => i.CurrentUpload!),
            ct,
            HttpContext.User);
        await Send.OkAsync(items, ct);
    }
}