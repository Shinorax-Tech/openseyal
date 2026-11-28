using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Designations;

public class CreateDesignationRequest
{
    public Guid DepartmentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid? ParentDesignationId { get; set; }
}

public class CreateDesignationValidator : Validator<CreateDesignationRequest>
{
    public CreateDesignationValidator()
    {
        RuleFor(x => x.DepartmentId)
            .NotEmpty().WithMessage("Department ID is required.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Designation title is required.")
            .MaximumLength(256).WithMessage("Designation title cannot exceed 256 characters.");
    }
}

public class CreateDesignationEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser,
                                       IStorageService storageService)
    : Endpoint<CreateDesignationRequest, DesignationResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<DesignationResponse>(201));
        Post("designations");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateDesignationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var department = await dbContext.Departments.AsNoTracking()
                                        .Where(d => d.Id == req.DepartmentId)
                                        .Select(d => new { d.BranchId }).SingleOrDefaultAsync(ct);

        if (department == null)
            throw new ApiException(400, "The specified department does not exist.", "DepartmentId");

        currentUser.EnsureScope(AppPermissions.DesignationsManage, department.BranchId, req.DepartmentId);

        if (req.ParentDesignationId.HasValue)
        {
            var parent = await dbContext.Designations.AuthorizeScope(
                                            currentUser,
                                            AppPermissions.DesignationsManage)
                                        .FirstOrDefaultAsync(
                                            d => d.Id == req.ParentDesignationId && d.OrganizationId == organizationId,
                                            ct);

            if (parent == null)
            {
                AddError(r => r.ParentDesignationId, "Invalid parent designation.");
                ThrowIfAnyErrors(400);
            }

            if (parent!.DepartmentId != req.DepartmentId)
            {
                AddError(
                    r => r.ParentDesignationId,
                    "A designation cannot report to a designation in a different department.");
                ThrowIfAnyErrors(400);
            }
        }

        var duplicateExists = await dbContext.Designations
                                             .AnyAsync(
                                                 d => d.DepartmentId == req.DepartmentId &&
                                                      d.ParentDesignationId == req.ParentDesignationId &&
                                                      EF.Functions.ILike(d.Title, req.Title),
                                                 ct);

        if (duplicateExists)
        {
            AddError(
                r => r.Title,
                "A designation with this title already exists under the selected parent in this department.");
            ThrowIfAnyErrors(409);
        }

        var designation = new Designation
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            DepartmentId = req.DepartmentId,
            Title = req.Title,
            ParentDesignationId = req.ParentDesignationId
        };

        dbContext.Designations.Add(designation);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.Designations.AsNoTracking()
                                         .Where(e => e.Id == designation.Id)
                                         .Select(DesignationResponse.Projection(storageService.PublicCdnPrefix))
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetDesignationEndpoint>(new { id = designation.Id }, responseDto, cancellation: ct);
    }
}