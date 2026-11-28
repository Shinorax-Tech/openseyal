using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Files.Attachments;

public sealed class GetEmployeeDocumentChecklistRequest
{
    public Guid EmployeeId { get; set; }
}

public sealed class GetEmployeeDocumentChecklistEndpoint(AppDbContext db,
                                                         ICurrentUserService user,
                                                         IEmployeeAssignmentService assignments)
    : Endpoint<GetEmployeeDocumentChecklistRequest, List<EmployeeDocumentChecklistItem>>
{
    public override void Configure()
    {
        Get("employees/{employeeId}/document-checklist");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetEmployeeDocumentChecklistRequest req, CancellationToken ct)
    {
        var items = await EmployeeDocumentChecklist.LoadAsync(db, user, assignments, req.EmployeeId, ct);
        await FileActionAccess.PopulateAsync(
            db,
            user,
            items.Where(i => i.CurrentUpload != null).Select(i => i.CurrentUpload!),
            ct,
            HttpContext.User);
        await Send.OkAsync(items, ct);
    }
}