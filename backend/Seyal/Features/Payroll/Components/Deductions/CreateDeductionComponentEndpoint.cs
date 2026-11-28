using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Deductions;

public class CreateDeductionComponentRequest
{
    public string DeductionName { get; set; } = string.Empty;
    public DeductionType DeductionType { get; set; }
    public bool IsRecurring { get; set; }
    public bool IsPreTax { get; set; }
    public ComponentStatus Status { get; set; } = ComponentStatus.Active;
}

public class CreateDeductionComponentValidator : Validator<CreateDeductionComponentRequest>
{
    public CreateDeductionComponentValidator()
    {
        RuleFor(x => x.DeductionName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.DeductionType).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class CreateDeductionComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateDeductionComponentRequest, DeductionComponentResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<DeductionComponentResponse>(201));
        Post("");
        Group<DeductionComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateDeductionComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var exists = await dbContext.DeductionComponents
                                    .AnyAsync(
                                        c => c.OrganizationId == organizationId &&
                                             c.DeductionName.ToLower() == req.DeductionName.ToLower(),
                                        ct);

        if (exists)
        {
            AddError(r => r.DeductionName, "A deduction component with this name already exists.");
            ThrowIfAnyErrors(409);
        }

        var component = new DeductionComponent
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            DeductionName = req.DeductionName,
            DeductionType = req.DeductionType,
            IsRecurring = req.IsRecurring,
            IsPreTax = req.IsPreTax,
            Status = req.Status,
            IsUserConfigurable = true // Automatically set to true for user-created deductions
        };

        dbContext.DeductionComponents.Add(component);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.DeductionComponents.AsNoTracking()
                                         .Where(e => e.Id == component.Id)
                                         .Select(DeductionComponentResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetDeductionComponentEndpoint>(
            new { id = component.Id },
            responseDto,
            cancellation: ct);
    }
}