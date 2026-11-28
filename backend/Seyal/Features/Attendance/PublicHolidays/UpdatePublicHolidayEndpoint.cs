using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class UpdatePublicHolidayRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public PublicHolidayType Type { get; set; }
    public Guid? BranchId { get; set; }
}

public class UpdatePublicHolidayValidator : Validator<UpdatePublicHolidayRequest>
{
    public UpdatePublicHolidayValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Holiday name is required.")
            .MaximumLength(256).WithMessage("Holiday name cannot exceed 256 characters.");

        RuleFor(x => x.Type).IsInEnum().WithMessage("Invalid holiday type.");
    }
}

public class UpdatePublicHolidayEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser)
    : Endpoint<UpdatePublicHolidayRequest, PublicHolidayResponse, UpdatePublicHolidayMapper>
{
    public override void Configure()
    {
        Patch("public-holidays/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(UpdatePublicHolidayRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(
            AppPermissions.PublicHolidaysManage,
            req.BranchId);
        var holiday = await dbContext.PublicHolidays.AuthorizeScope(
                                         currentUser,
                                         AppPermissions.PublicHolidaysManage)
                                     .Include(h => h.Branch)
                                     .FirstOrDefaultAsync(h => h.Id == req.Id, ct);

        if (holiday == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (req.BranchId.HasValue && req.BranchId != holiday.BranchId)
        {
            var branchExists = await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct);

            if (!branchExists)
                throw new ApiException(400, "Invalid branch selected.", "BranchId");
        }

        var duplicateExists = await dbContext.PublicHolidays
                                             .AnyAsync(
                                                 h => h.Id != req.Id &&
                                                      h.OrganizationId == holiday.OrganizationId &&
                                                      h.Date == req.Date &&
                                                      h.BranchId == req.BranchId &&
                                                      EF.Functions.ILike(h.Name, req.Name),
                                                 ct);

        if (duplicateExists)
        {
            AddError("Another holiday with this name and date already exists for the targeted scope.");
            ThrowIfAnyErrors(409);
        }

        dbContext.RequireVersion(holiday, req.IfMatch);

        Map.UpdateEntity(req, holiday);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(holiday);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdatePublicHolidayMapper : Mapper<UpdatePublicHolidayRequest, PublicHolidayResponse, PublicHoliday>
{
    public override PublicHoliday UpdateEntity(UpdatePublicHolidayRequest r, PublicHoliday holiday)
    {
        holiday.Name = r.Name;
        holiday.Date = r.Date;
        holiday.Type = r.Type;
        holiday.BranchId = r.BranchId;

        return holiday;
    }

    public override PublicHolidayResponse FromEntity(PublicHoliday e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            Name = e.Name,
            Date = e.Date,
            Type = e.Type,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            ConcurrencyToken = e.xmin.ToString()
        };
}