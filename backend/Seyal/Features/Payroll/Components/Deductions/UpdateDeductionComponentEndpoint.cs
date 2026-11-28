using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Components.Deductions;

public class UpdateDeductionComponentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string DeductionName { get; set; } = string.Empty;
    public DeductionType DeductionType { get; set; }
    public bool IsRecurring { get; set; }
    public bool IsPreTax { get; set; }
    public ComponentStatus Status { get; set; }
}

public class UpdateDeductionComponentValidator : Validator<UpdateDeductionComponentRequest>
{
    public UpdateDeductionComponentValidator()
    {
        RuleFor(x => x.DeductionName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.DeductionType).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class UpdateDeductionComponentEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateDeductionComponentRequest, DeductionComponentResponse, UpdateDeductionComponentMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<DeductionComponentGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpdateDeductionComponentRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var component = await dbContext.DeductionComponents
                                       .FirstOrDefaultAsync(
                                           c => c.Id == req.Id && c.OrganizationId == organizationId,
                                           ct);

        if (component == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<DeductionComponent>(component, req.IfMatch);

        if (!string.Equals(req.DeductionName, component.DeductionName, StringComparison.CurrentCultureIgnoreCase))
        {
            var duplicateExists = await dbContext.DeductionComponents
                                                 .AnyAsync(
                                                     c => c.OrganizationId == organizationId &&
                                                          c.Id != req.Id &&
                                                          c.DeductionName.ToLower() == req.DeductionName.ToLower(),
                                                     ct);

            if (duplicateExists)
            {
                AddError(r => r.DeductionName, "Another deduction component with this name already exists.");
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
    UpdateDeductionComponentMapper : Mapper<UpdateDeductionComponentRequest, DeductionComponentResponse,
    DeductionComponent>
{
    public override DeductionComponent UpdateEntity(UpdateDeductionComponentRequest r, DeductionComponent component)
    {
        component.DeductionName = r.DeductionName;
        component.DeductionType = r.DeductionType;
        component.IsRecurring = r.IsRecurring;
        component.IsPreTax = r.IsPreTax;
        component.Status = r.Status;

        return component;
    }

    public override DeductionComponentResponse FromEntity(DeductionComponent e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            DeductionName = e.DeductionName,
            DeductionType = e.DeductionType,
            IsRecurring = e.IsRecurring,
            IsPreTax = e.IsPreTax,
            IsUserConfigurable = e.IsUserConfigurable,
            Status = e.Status,
            ConcurrencyToken = e.xmin.ToString()
        };
}