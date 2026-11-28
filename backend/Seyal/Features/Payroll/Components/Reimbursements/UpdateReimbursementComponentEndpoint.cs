using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Reimbursements;

public class UpdateReimbursementComponentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;
    public ReimbursementType ReimbursementType { get; set; }
    public decimal MaxLimit { get; set; }
    public CarryForwardOption CarryForwardOption { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public bool IsFbpComponent { get; set; }
    public bool IsOptIn { get; set; }
    public ComponentStatus Status { get; set; }
}

public class UpdateReimbursementComponentValidator : Validator<UpdateReimbursementComponentRequest>
{
    public UpdateReimbursementComponentValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.ReimbursementType).IsInEnum();
        RuleFor(x => x.MaxLimit).GreaterThanOrEqualTo(0).WithMessage("MaxLimit must be greater than or equal to 0.");
        RuleFor(x => x.CarryForwardOption).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class UpdateReimbursementComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateReimbursementComponentRequest, ReimbursementComponentResponse, UpdateReimbursementComponentMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<ReimbursementComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
        Definition.RequirePermission(AppPermissions.ReimbursementsManage, true);
    }

    public override async Task HandleAsync(UpdateReimbursementComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.ReimbursementComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<ReimbursementComponent>(component, req.IfMatch);

        if (!string.Equals(req.DisplayName, component.DisplayName, StringComparison.CurrentCultureIgnoreCase))
        {
            var duplicateExists = await dbContext.ReimbursementComponents
                                                 .AnyAsync(
                                                     c => c.OrganizationId == organizationId &&
                                                          c.Id != req.Id &&
                                                          c.DisplayName.ToLower() == req.DisplayName.ToLower(),
                                                     ct);

            if (duplicateExists)
            {
                AddError(r => r.DisplayName, "Another reimbursement component with this name already exists.");
                ThrowIfAnyErrors(409);
            }
        }

        Map.UpdateEntity(req, component);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(component);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateReimbursementComponentMapper : Mapper<UpdateReimbursementComponentRequest, ReimbursementComponentResponse,
    ReimbursementComponent>
{
    public override ReimbursementComponent UpdateEntity(UpdateReimbursementComponentRequest r,
                                                        ReimbursementComponent component)
    {
        component.DisplayName = r.DisplayName;
        component.ReimbursementType = r.ReimbursementType;
        component.MaxLimit = r.MaxLimit;
        component.CarryForwardOption = r.CarryForwardOption;
        component.IsIncludedInCtc = r.IsIncludedInCtc;
        component.IsIncludedInSalaryStructure = r.IsIncludedInSalaryStructure;
        component.IsFbpComponent = r.IsFbpComponent;
        component.IsOptIn = r.IsOptIn;
        component.Status = r.Status;

        return component;
    }

    public override ReimbursementComponentResponse FromEntity(ReimbursementComponent e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            DisplayName = e.DisplayName,
            ReimbursementType = e.ReimbursementType,
            MaxLimit = e.MaxLimit,
            CarryForwardOption = e.CarryForwardOption,
            IsIncludedInCtc = e.IsIncludedInCtc,
            IsIncludedInSalaryStructure = e.IsIncludedInSalaryStructure,
            IsFbpComponent = e.IsFbpComponent,
            IsOptIn = e.IsOptIn,
            Status = e.Status,
            ConcurrencyToken = e.xmin.ToString()
        };
}