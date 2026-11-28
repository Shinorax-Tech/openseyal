using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Departments;

public class UpdateDepartmentRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class UpdateDepartmentValidator : Validator<UpdateDepartmentRequest>
{
    public UpdateDepartmentValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Department name is required.")
            .MaximumLength(256).WithMessage("Department name cannot exceed 256 characters.");
    }
}

public class UpdateDepartmentEndpoint(AppDbContext dbContext,
                                      IStorageService storageService,
                                      ICurrentUserService currentUser)
    : Endpoint<UpdateDepartmentRequest, DepartmentResponse>
{
    public override void Configure()
    {
        Patch("departments/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DepartmentsManage);
    }

    public override async Task HandleAsync(UpdateDepartmentRequest req, CancellationToken ct)
    {
        var department = await dbContext.Departments
                                        .AuthorizeScope(
                                            currentUser,
                                            AppPermissions.DepartmentsManage).FirstOrDefaultAsync(
                                            d => d.Id == req.Id,
                                            ct);

        if (department == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var targetBranchId = req.BranchId ?? department.BranchId;
        currentUser.EnsureScope(AppPermissions.DepartmentsManage, targetBranchId, department.Id);

        if (req.BranchId.HasValue && req.BranchId.Value != department.BranchId)
        {
            var branchExists = await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId.Value, ct);

            if (!branchExists)
            {
                AddError(r => r.BranchId, "The specified branch does not exist.");
                ThrowIfAnyErrors(400);
            }

            var hasEmployees = await dbContext.Employees.AnyAsync(e => e.DepartmentId == department.Id, ct);

            if (hasEmployees)
            {
                throw new ApiException(
                    409,
                    "Cannot move department to another branch while active employees are assigned to it. Reassign employees first.");
            }
        }

        var duplicateExists = await dbContext.Departments
                                             .AnyAsync(
                                                 d => d.Id != req.Id &&
                                                      d.BranchId == targetBranchId &&
                                                      EF.Functions.ILike(d.Name, req.Name),
                                                 ct);

        if (duplicateExists)
        {
            AddError(r => r.Name, "Another department with this name already exists in this branch.");
            ThrowIfAnyErrors(409);
        }

        dbContext.RequireVersion(department, req.IfMatch);

        department.Name = req.Name;
        department.BranchId = targetBranchId;

        await dbContext.SaveChangesAsync(ct);

        var branchName =
            await dbContext.Branches.Where(b => b.Id == department.BranchId).Select(b => b.Name)
                           .FirstOrDefaultAsync(ct) ??
            string.Empty;

        var cdnPrefix = storageService.PublicCdnPrefix;
        var response = new DepartmentResponse
        {
            DeletedAt = department.DeletedAt,
            Id = department.Id,
            BranchId = department.BranchId,
            BranchName = branchName,
            Name = department.Name,
            EmployeeCount = await dbContext.Employees.CountAsync(e => e.DepartmentId == department.Id, ct),
            ProfileImageUrl = await dbContext.ProfileImages.Where(p => p.DepartmentId == department.Id)
                                             .Select(p => cdnPrefix + p.ObjectKey)
                                             .FirstOrDefaultAsync(ct),
            ProfileImageConcurrencyToken = await dbContext.ProfileImages.Where(p => p.DepartmentId == department.Id)
                                                          .Select(p => p.xmin.ToString())
                                                          .FirstOrDefaultAsync(ct),
            ConcurrencyToken = department.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}