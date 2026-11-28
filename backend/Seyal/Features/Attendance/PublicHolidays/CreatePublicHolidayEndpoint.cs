using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.PublicHolidays;

public class CreatePublicHolidayRequest
{
    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public PublicHolidayType Type { get; set; }
    public Guid? BranchId { get; set; }
}

public class CreatePublicHolidayValidator : Validator<CreatePublicHolidayRequest>
{
    public CreatePublicHolidayValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Holiday name is required.")
            .MaximumLength(256).WithMessage("Holiday name cannot exceed 256 characters.");

        RuleFor(x => x.Type).IsInEnum().WithMessage("Invalid holiday type.");
    }
}

public class CreatePublicHolidayEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser)
    : Endpoint<CreatePublicHolidayRequest, PublicHolidayResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<PublicHolidayResponse>(201));
        Post("public-holidays");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.PublicHolidaysManage);
    }

    public override async Task HandleAsync(CreatePublicHolidayRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(
            AppPermissions.PublicHolidaysManage,
            req.BranchId);
        var organizationId = currentUser.OrganizationId!.Value;

        if (req.BranchId.HasValue)
        {
            var branchExists = await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct);

            if (!branchExists)
                throw new ApiException(400, "Invalid branch selected.", "BranchId");
        }

        var duplicateExists = await dbContext.PublicHolidays.AuthorizeScope(
                                                 currentUser,
                                                 AppPermissions.PublicHolidaysManage)
                                             .AnyAsync(
                                                 h => h.OrganizationId == organizationId &&
                                                      h.Date == req.Date &&
                                                      h.BranchId == req.BranchId &&
                                                      EF.Functions.ILike(h.Name, req.Name),
                                                 ct);

        if (duplicateExists)
        {
            AddError(
                "A holiday with this name and date already exists for the targeted scope (Branch or Organization-wide).");
            ThrowIfAnyErrors(409);
        }

        var holiday = new PublicHoliday
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            Name = req.Name,
            Date = req.Date,
            Type = req.Type,
            BranchId = req.BranchId
        };

        dbContext.PublicHolidays.Add(holiday);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.PublicHolidays.AsNoTracking()
                                         .Where(e => e.Id == holiday.Id)
                                         .Select(PublicHolidayResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetPublicHolidayEndpoint>(new { id = holiday.Id }, responseDto, cancellation: ct);
    }
}