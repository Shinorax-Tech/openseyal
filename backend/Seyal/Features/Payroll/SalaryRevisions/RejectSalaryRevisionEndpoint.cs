using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class RejectSalaryRevisionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RejectSalaryRevisionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RejectSalaryRevisionRequest, SalaryRevisionResponse, RejectSalaryRevisionMapper>
{
    public override void Configure()
    {
        Post("{id}/reject");
        Group<SalaryRevisionGroup>();
        Definition.RequirePermission(AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(RejectSalaryRevisionRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var revision = await dbContext.SalaryRevisions.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.PayrollApprove)
                                      .Include(r => r.Employee).ThenInclude(e => e.User)
                                      .Include(r => r.Employee).ThenInclude(e => e.Branch)
                                      .Include(r => r.Employee).ThenInclude(e => e.Department)
                                      .FirstOrDefaultAsync(
                                          r => r.Id == req.Id && r.OrganizationId == organizationId,
                                          ct);

        if (revision == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (revision.RevisionStatus != RevisionStatus.Pending)
        {
            throw new ApiException(
                409,
                $"Cannot reject a salary revision that is currently {revision.RevisionStatus}. It must be Pending.");
        }

        dbContext.RequireVersion(revision, req.IfMatch);

        revision.RevisionStatus = RevisionStatus.Rejected;

        await dbContext.SaveChangesAsync(ct);

        await new SalaryRevisionRejectedEvent
        {
            OrganizationId = revision.OrganizationId,
            BranchId = revision.BranchId,
            EmployeeId = revision.EmployeeId,
            RevisionId = revision.Id,
            EffectiveFrom = revision.EffectiveFrom
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(revision);
        await SalaryRevisionResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class RejectSalaryRevisionMapper
    : Mapper<RejectSalaryRevisionRequest, SalaryRevisionResponse, SalaryRevision>
{
    public override SalaryRevisionResponse FromEntity(SalaryRevision e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id, EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            EffectiveFrom = e.EffectiveFrom, PayoutMonth = e.PayoutMonth,
            PreviousCtc = e.PreviousCtc, RevisedCtc = e.RevisedCtc,
            RevisionStatus = e.RevisionStatus, ChangeInPercentage = e.ChangeInPercentage,
            Components = e.Components.Select(c => new SalaryRevisionComponentDto
            {
                ComponentId = c.ComponentId, ComponentType = c.ComponentType,
                CalculationType = c.CalculationType, Value = c.Value
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}