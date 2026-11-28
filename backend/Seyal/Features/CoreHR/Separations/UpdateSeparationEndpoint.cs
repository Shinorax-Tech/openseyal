using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Separations;

public class UpdateSeparationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public SeparationType SeparationType { get; set; }
    public DateOnly? NoticeDate { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool Pf { get; set; }
    public bool SettlementDone { get; set; }
    public DateOnly? SettlementDate { get; set; }
}

public class UpdateSeparationValidator : Validator<UpdateSeparationRequest>
{
    public UpdateSeparationValidator()
    {
        RuleFor(x => x.SeparationType).IsInEnum().WithMessage("Invalid separation type.");

        RuleFor(x => x.Reason)
            .MaximumLength(1024).WithMessage("Reason cannot exceed 1024 characters.");

        RuleFor(x => x.NoticeDate)
            .LessThanOrEqualTo(x => x.LastWorkingDay)
            .When(x => x.NoticeDate.HasValue)
            .WithMessage("Notice date cannot be after the last working day.");
    }
}

public class UpdateSeparationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateSeparationRequest, SeparationResponse, UpdateSeparationMapper>
{
    public override void Configure()
    {
        Patch("separations/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(SeparationAccess.ManagementPermission);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateSeparationRequest req, CancellationToken ct)
    {
        var separation = await dbContext.EmployeeSeparations.Managed(currentUser)
                                        .Include(s => s.Employee)
                                        .ThenInclude(e => e.User)
                                        .Include(s => s.Employee).ThenInclude(e => e.Branch)
                                        .Include(s => s.Employee).ThenInclude(e => e.Department)
                                        .FirstOrDefaultAsync(s => s.Id == req.Id, ct);

        if (separation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(separation, req.IfMatch);

        Map.UpdateEntity(req, separation);
        separation.UpdatedById = currentUser.EmployeeId;

        // Keep the Employee profile in sync if they are currently offboarded
        if (separation.Employee.Status == EmployeeStatus.Separated)
            separation.Employee.ExitDate = req.LastWorkingDay;

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(separation);
        await SeparationAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateSeparationMapper : Mapper<UpdateSeparationRequest, SeparationResponse, EmployeeSeparation>
{
    public override EmployeeSeparation UpdateEntity(UpdateSeparationRequest r, EmployeeSeparation separation)
    {
        separation.SeparationType = r.SeparationType;
        separation.NoticeDate = r.NoticeDate;
        separation.LastWorkingDay = r.LastWorkingDay;
        separation.Reason = r.Reason;
        separation.Pf = r.Pf;
        separation.SettlementDone = r.SettlementDone;
        separation.SettlementDate = r.SettlementDate;

        return separation;
    }

    public override SeparationResponse FromEntity(EmployeeSeparation e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            SeparationType = e.SeparationType,
            NoticeDate = e.NoticeDate,
            LastWorkingDay = e.LastWorkingDay,
            Reason = e.Reason,
            Pf = e.Pf,
            SettlementDone = e.SettlementDone,
            SettlementDate = e.SettlementDate,
            UpdatedById = e.UpdatedById,
            ConcurrencyToken = e.xmin.ToString()
        };
}