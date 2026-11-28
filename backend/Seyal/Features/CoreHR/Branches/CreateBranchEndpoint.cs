using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches;

public class CreateBranchRequest
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public bool IsHq { get; set; }
    public string? Timezone { get; set; }
    public CurrencyCode? Currency { get; set; }
    public string? EmployeeCodePattern { get; set; }
    public Guid? WorkWeekProfileId { get; set; }
}

public class CreateBranchValidator : Validator<CreateBranchRequest>
{
    public CreateBranchValidator(IEmployeeCodeGeneratorService codeGenerator)
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Branch name is required.")
            .MaximumLength(256).WithMessage("Branch name cannot exceed 256 characters.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Branch code is required.")
            .MaximumLength(50).WithMessage("Branch code cannot exceed 50 characters.");

        RuleFor(x => x.Timezone)
            .MaximumLength(100)
            .Must(TimezoneValidator.IsValid).WithMessage("Invalid IANA timezone identifier.");

        RuleFor(x => x.Currency).IsInEnum();

        RuleFor(x => x.EmployeeCodePattern)
            .MaximumLength(128)
            .Custom((pattern, context) =>
            {
                if (string.IsNullOrWhiteSpace(pattern))
                    return;

                if (!codeGenerator.ValidatePattern(pattern, out var error))
                    context.AddFailure("EmployeeCodePattern", error ?? "Invalid pattern format.");
            });
    }
}

public class CreateBranchEndpoint(AppDbContext dbContext,
                                  ICurrentUserService currentUser,
                                  ITimezoneService tzService)
    : Endpoint<CreateBranchRequest, BranchResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<BranchResponse>(201));
        Post("branches");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage, true);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateBranchRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var duplicate = await dbContext.Branches.AuthorizeScope(currentUser, AppPermissions.OrganizationManage)
                                       .IgnoreQueryFilters(["SoftDelete"])
                                       .FirstOrDefaultAsync(
                                           b => b.OrganizationId == organizationId && b.Code == req.Code,
                                           ct);

        if (duplicate != null)
        {
            var msg = duplicate.DeletedAt != null
                          ? "This code belongs to a deleted branch. Please restore it or use a different code."
                          : "A branch with this code already exists in your organization.";

            AddError(r => r.Code, msg);
            ThrowIfAnyErrors(409);
        }

        if (req.WorkWeekProfileId.HasValue)
        {
            var profileExists = await dbContext.WorkWeekProfiles
                                               .AnyAsync(
                                                   w => w.Id == req.WorkWeekProfileId &&
                                                        w.OrganizationId == organizationId,
                                                   ct);

            if (!profileExists)
            {
                AddError(r => r.WorkWeekProfileId, "Invalid Work Week Profile selected.");
                ThrowIfAnyErrors(400);
            }
        }

        var branch = new Branch
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            Name = req.Name,
            Code = req.Code,
            IsHq = req.IsHq,
            Timezone = req.Timezone,
            Currency = req.Currency,
            EmployeeCodePattern = string.IsNullOrWhiteSpace(req.EmployeeCodePattern)
                                      ? "{BRANCH_CODE}-{SEQ:4}"
                                      : req.EmployeeCodePattern.Trim(),
            WorkWeekProfileId = req.WorkWeekProfileId
        };

        var hasAnyBranch = await dbContext.Branches.AnyAsync(ct);

        if (!hasAnyBranch)
            branch.IsHq = true;
        else if (branch.IsHq)
        {
            var existingHq = await dbContext.Branches.FirstOrDefaultAsync(b => b.IsHq, ct);
            if (existingHq != null)
                existingHq.IsHq = false;
        }

        dbContext.Branches.Add(branch);
        await dbContext.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        await tzService.UpdateBranchTimezoneCacheAsync(
            branch.OrganizationId,
            branch.Id,
            branch.Timezone,
            branch.IsHq,
            ct);

        var responseDto = await dbContext.Branches.AsNoTracking()
                                         .Where(e => e.Id == branch.Id)
                                         .Select(BranchResponse.Projection())
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetBranchEndpoint>(new { id = branch.Id }, responseDto, cancellation: ct);
    }
}