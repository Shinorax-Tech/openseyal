using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Reimbursements;

public class CreateReimbursementComponentRequest
{
    public string DisplayName { get; set; } = string.Empty;
    public ReimbursementType ReimbursementType { get; set; }
    public decimal MaxLimit { get; set; }
    public CarryForwardOption CarryForwardOption { get; set; }
    public bool IsIncludedInCtc { get; set; }
    public bool IsIncludedInSalaryStructure { get; set; }
    public bool IsFbpComponent { get; set; }
    public bool IsOptIn { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
}

public class CreateReimbursementComponentValidator : Validator<CreateReimbursementComponentRequest>
{
    public CreateReimbursementComponentValidator()
    {
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.ReimbursementType).IsInEnum();
        RuleFor(x => x.MaxLimit).GreaterThanOrEqualTo(0).WithMessage("MaxLimit must be greater than or equal to 0.");
        RuleFor(x => x.CarryForwardOption).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class CreateReimbursementComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateReimbursementComponentRequest, ReimbursementComponentResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<ReimbursementComponentResponse>(201));
        Post("");
        Group<ReimbursementComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
        Definition.RequirePermission(AppPermissions.ReimbursementsManage, true);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateReimbursementComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var exists = await dbContext.ReimbursementComponents
                                    .AnyAsync(
                                        c => c.OrganizationId == organizationId &&
                                             c.DisplayName.ToLower() == req.DisplayName.ToLower(),
                                        ct);

        if (exists)
        {
            AddError(r => r.DisplayName, "A reimbursement component with this display name already exists.");
            ThrowIfAnyErrors(409);
        }

        var component = new ReimbursementComponent
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            DisplayName = req.DisplayName,
            ReimbursementType = req.ReimbursementType,
            MaxLimit = req.MaxLimit,
            CarryForwardOption = req.CarryForwardOption,
            IsIncludedInCtc = req.IsIncludedInCtc,
            IsIncludedInSalaryStructure = req.IsIncludedInSalaryStructure,
            IsFbpComponent = req.IsFbpComponent,
            IsOptIn = req.IsOptIn,
            Status = req.Status
        };

        dbContext.ReimbursementComponents.Add(component);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.ReimbursementComponents.AsNoTracking()
                                         .Where(e => e.Id == component.Id)
                                         .Select(ReimbursementComponentResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetReimbursementComponentEndpoint>(
            new { id = component.Id },
            responseDto,
            cancellation: ct);
    }
}