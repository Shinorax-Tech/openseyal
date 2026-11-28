using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Designations;

public class UpdateDesignationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public Guid? ParentDesignationId { get; set; }
}

public class UpdateDesignationValidator : Validator<UpdateDesignationRequest>
{
    public UpdateDesignationValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Designation title is required.")
            .MaximumLength(256).WithMessage("Designation title cannot exceed 256 characters.");
    }
}

public class UpdateDesignationEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser)
    : Endpoint<UpdateDesignationRequest, DesignationResponse>
{
    public override void Configure()
    {
        Patch("designations/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
    }

    public override async Task HandleAsync(UpdateDesignationRequest req, CancellationToken ct)
    {
        await using var hierarchyTransaction = await dbContext.Database.BeginTransactionAsync(ct);
        var hierarchy = await HierarchyIntegrity.LoadAsync(dbContext, false, ct);

        var designation = await dbContext.Designations.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.DesignationsManage)
                                         .Include(d => d.Department)
                                         .ThenInclude(dept => dept.Branch)
                                         .Include(d => d.ProfileImage)
                                         .FirstOrDefaultAsync(d => d.Id == req.Id, ct);

        if (designation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (req.ParentDesignationId.HasValue && req.ParentDesignationId != designation.ParentDesignationId)
        {
            if (req.ParentDesignationId == req.Id)
            {
                AddError(r => r.ParentDesignationId, "A designation cannot be its own parent.");
                ThrowIfAnyErrors(400);
            }

            var parent = await dbContext.Designations.FirstOrDefaultAsync(d => d.Id == req.ParentDesignationId, ct);

            if (parent == null)
            {
                AddError(r => r.ParentDesignationId, "Invalid parent designation.");
                ThrowIfAnyErrors(400);
            }

            if (parent!.DepartmentId != designation.DepartmentId)
            {
                AddError(
                    r => r.ParentDesignationId,
                    "A designation cannot report to a designation in a different department.");
                ThrowIfAnyErrors(400);
            }

            var hasCycle = hierarchy.WouldCycle(req.Id, req.ParentDesignationId);

            if (hasCycle)
            {
                AddError(
                    r => r.ParentDesignationId,
                    "Circular dependency detected. The selected parent is currently a subordinate of this designation.");
                ThrowIfAnyErrors(409);
            }
        }

        var duplicateExists = await dbContext.Designations
                                             .AnyAsync(
                                                 d => d.Id != req.Id &&
                                                      d.DepartmentId == designation.DepartmentId &&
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

        dbContext.RequireVersion(designation, req.IfMatch);

        designation.Title = req.Title;
        designation.ParentDesignationId = req.ParentDesignationId;

        await dbContext.SaveChangesAsync(ct);
        await hierarchyTransaction.CommitAsync(ct);

        var response = new DesignationResponse
        {
            DeletedAt = designation.DeletedAt,
            Id = designation.Id,
            DepartmentId = designation.DepartmentId,
            DepartmentName = designation.Department.Name,
            BranchId = designation.Department.BranchId,
            BranchName = designation.Department.Branch.Name,
            Title = designation.Title,
            ParentDesignationId = designation.ParentDesignationId,
            ParentDesignationTitle = designation.ParentDesignationId.HasValue
                                         ? await dbContext
                                                 .Designations.Where(d => d.Id == designation.ParentDesignationId)
                                                 .Select(d => d.Title).FirstOrDefaultAsync(ct)
                                         : null,
            ProfileImageConcurrencyToken = designation.ProfileImage?.xmin.ToString(),
            ConcurrencyToken = designation.xmin.ToString()
        };

        await Send.OkAsync(response, ct);
    }
}