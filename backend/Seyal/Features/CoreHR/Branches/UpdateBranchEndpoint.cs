using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches;

public class UpdateBranchRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public bool IsHq { get; set; }
    public string? Timezone { get; set; }
    public CurrencyCode? Currency { get; set; }
    public string? EmployeeCodePattern { get; set; }
    public Guid? WorkWeekProfileId { get; set; }
}

public class UpdateBranchValidator : Validator<UpdateBranchRequest>
{
    public UpdateBranchValidator(IEmployeeCodeGeneratorService codeGenerator)
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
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

public class UpdateBranchEndpoint(AppDbContext dbContext,
                                  ICurrentUserService currentUser,
                                  ITimezoneService tzService) : Endpoint<UpdateBranchRequest, BranchResponse>
{
    public override void Configure()
    {
        Patch("branches/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(UpdateBranchRequest req, CancellationToken ct)
    {
        var branch = await dbContext.Branches.AuthorizeScope(currentUser, AppPermissions.OrganizationManage)
                                    .FirstOrDefaultAsync(b => b.Id == req.Id, ct);

        if (branch == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var duplicate = await dbContext.Branches
                                       .IgnoreQueryFilters(["SoftDelete"])
                                       .FirstOrDefaultAsync(
                                           b => b.OrganizationId == branch.OrganizationId &&
                                                b.Code == req.Code &&
                                                b.Id != req.Id,
                                           ct);

        if (duplicate != null)
        {
            var msg = duplicate.DeletedAt != null
                          ? "This code belongs to a deleted branch. Please restore it or use a different code."
                          : "Another branch with this code already exists.";
            AddError(r => r.Code, msg);
            ThrowIfAnyErrors(409);
        }

        if (req.WorkWeekProfileId.HasValue && req.WorkWeekProfileId != branch.WorkWeekProfileId)
        {
            var profileExists = await dbContext.WorkWeekProfiles
                                               .AnyAsync(
                                                   w => w.Id == req.WorkWeekProfileId &&
                                                        w.OrganizationId == branch.OrganizationId,
                                                   ct);

            if (!profileExists)
            {
                AddError(r => r.WorkWeekProfileId, "Invalid Work Week Profile selected.");
                ThrowIfAnyErrors(400);
            }
        }

        dbContext.RequireVersion(branch, req.IfMatch);

        var wasHq = branch.IsHq;

        switch (req.IsHq)
        {
            case true when !branch.IsHq:
                var existingHq = await dbContext.Branches.FirstOrDefaultAsync(b => b.IsHq, ct);
                if (existingHq != null)
                    existingHq.IsHq = false;
                branch.IsHq = true;

                break;
            case false when branch.IsHq:
                var otherBranchesExist = await dbContext.Branches.AnyAsync(b => b.Id != req.Id, ct);

                if (!otherBranchesExist)
                {
                    AddError(r => r.IsHq, "The only branch must remain HQ.");
                    ThrowIfAnyErrors(409);
                }

                branch.IsHq = false;

                break;
        }

        branch.Name = req.Name;
        branch.Code = req.Code;
        branch.Timezone = req.Timezone;
        branch.Currency = req.Currency;
        branch.WorkWeekProfileId = req.WorkWeekProfileId;
        if (!string.IsNullOrWhiteSpace(req.EmployeeCodePattern))
            branch.EmployeeCodePattern = req.EmployeeCodePattern.Trim();

        await dbContext.SaveChangesAsync(ct);

        if (wasHq && !branch.IsHq)
            await tzService.ClearBranchTimezoneCacheAsync(branch.OrganizationId, branch.Id, true, ct);
        await tzService.UpdateBranchTimezoneCacheAsync(
            branch.OrganizationId,
            branch.Id,
            branch.Timezone,
            branch.IsHq,
            ct);

        var response = new BranchResponse
        {
            DeletedAt = branch.DeletedAt,
            Id = branch.Id,
            Name = branch.Name,
            Code = branch.Code,
            IsHq = branch.IsHq,
            Timezone = branch.Timezone,
            Currency = branch.Currency,
            EmployeeCodePattern = branch.EmployeeCodePattern,
            WorkWeekProfileId = branch.WorkWeekProfileId,
            ConcurrencyToken = branch.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}