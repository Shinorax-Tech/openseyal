using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Departments;

public class CreateDepartmentRequest
{
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class CreateDepartmentValidator : Validator<CreateDepartmentRequest>
{
    public CreateDepartmentValidator()
    {
        RuleFor(x => x.BranchId)
            .NotEmpty().WithMessage("Branch ID is required.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Department name is required.")
            .MaximumLength(256).WithMessage("Department name cannot exceed 256 characters.");
    }
}

public class CreateDepartmentEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser,
                                      IStorageService storageService)
    : Endpoint<CreateDepartmentRequest, DepartmentResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<DepartmentResponse>(201));
        Post("departments");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.DepartmentsManage);
    }

    public override async Task HandleAsync(CreateDepartmentRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.DepartmentsManage, req.BranchId);
        var branchExists = await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct);

        if (!branchExists)
        {
            AddError(r => r.BranchId, "The specified branch does not exist.");
            ThrowIfAnyErrors(400);
        }

        var duplicateExists = await dbContext.Departments.AuthorizeScope(
                                                 currentUser,
                                                 AppPermissions.DepartmentsManage)
                                             .AnyAsync(
                                                 d => d.BranchId == req.BranchId &&
                                                      EF.Functions.ILike(d.Name, req.Name),
                                                 ct);

        if (duplicateExists)
        {
            AddError(r => r.Name, "A department with this name already exists in this branch.");
            ThrowIfAnyErrors(409);
        }

        var department = new Department
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            BranchId = req.BranchId,
            Name = req.Name
        };

        dbContext.Departments.Add(department);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.Departments.AsNoTracking()
                                         .Where(e => e.Id == department.Id)
                                         .Select(DepartmentResponse.Projection(storageService.PublicCdnPrefix))
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetDepartmentEndpoint>(new { id = department.Id }, responseDto, cancellation: ct);
    }
}