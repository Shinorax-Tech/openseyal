using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

public class UpdateWorkWeekProfileRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? Description { get; set; }

    public int[] Monday { get; set; } = [];
    public int[] Tuesday { get; set; } = [];
    public int[] Wednesday { get; set; } = [];
    public int[] Thursday { get; set; } = [];
    public int[] Friday { get; set; } = [];
    public int[] Saturday { get; set; } = [];
    public int[] Sunday { get; set; } = [];
}

public class UpdateWorkWeekProfileValidator : Validator<UpdateWorkWeekProfileRequest>
{
    public UpdateWorkWeekProfileValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Profile name is required.")
            .MaximumLength(256).WithMessage("Profile name cannot exceed 256 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(1024).WithMessage("Description cannot exceed 1024 characters.");

        RuleFor(x => x.Monday).Must(WorkWeekProfileRules.BeValidOccurrences).WithMessage("Invalid occurrences array.");
        RuleFor(x => x.Tuesday).Must(WorkWeekProfileRules.BeValidOccurrences).WithMessage("Invalid occurrences array.");
        RuleFor(x => x.Wednesday).Must(WorkWeekProfileRules.BeValidOccurrences)
                                 .WithMessage("Invalid occurrences array.");
        RuleFor(x => x.Thursday).Must(WorkWeekProfileRules.BeValidOccurrences)
                                .WithMessage("Invalid occurrences array.");
        RuleFor(x => x.Friday).Must(WorkWeekProfileRules.BeValidOccurrences).WithMessage("Invalid occurrences array.");
        RuleFor(x => x.Saturday).Must(WorkWeekProfileRules.BeValidOccurrences)
                                .WithMessage("Invalid occurrences array.");
        RuleFor(x => x.Sunday).Must(WorkWeekProfileRules.BeValidOccurrences).WithMessage("Invalid occurrences array.");
    }
}

public class UpdateWorkWeekProfileEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser)
    : Endpoint<UpdateWorkWeekProfileRequest, WorkWeekProfileResponse, UpdateWorkWeekProfileMapper>
{
    public override void Configure()
    {
        Patch("work-week-profiles/{id}");
        Group<AttendanceGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(UpdateWorkWeekProfileRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, req.BranchId);
        var profile = await dbContext.WorkWeekProfiles
                                     .AuthorizeScope(
                                         currentUser,
                                         AppPermissions.AttendanceManage).Include(w => w.Branch)
                                     .FirstOrDefaultAsync(w => w.Id == req.Id, ct);

        if (profile == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var duplicateExists = await dbContext.WorkWeekProfiles
                                             .AnyAsync(w => w.Id != req.Id && EF.Functions.ILike(w.Name, req.Name), ct);

        if (duplicateExists)
        {
            AddError(r => r.Name, "Another work week profile with this name already exists.");
            ThrowIfAnyErrors(409);
        }

        dbContext.RequireVersion(profile, req.IfMatch);

        Map.UpdateEntity(req, profile);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(profile);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateWorkWeekProfileMapper : Mapper<UpdateWorkWeekProfileRequest, WorkWeekProfileResponse, WorkWeekProfile>
{
    public override WorkWeekProfile UpdateEntity(UpdateWorkWeekProfileRequest r, WorkWeekProfile profile)
    {
        profile.Name = r.Name;
        profile.BranchId = r.BranchId;
        profile.Description = r.Description;
        profile.Monday = r.Monday.Order().ToArray();
        profile.Tuesday = r.Tuesday.Order().ToArray();
        profile.Wednesday = r.Wednesday.Order().ToArray();
        profile.Thursday = r.Thursday.Order().ToArray();
        profile.Friday = r.Friday.Order().ToArray();
        profile.Saturday = r.Saturday.Order().ToArray();
        profile.Sunday = r.Sunday.Order().ToArray();

        return profile;
    }

    public override WorkWeekProfileResponse FromEntity(WorkWeekProfile e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            Name = e.Name,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            Description = e.Description,
            Monday = e.Monday,
            Tuesday = e.Tuesday,
            Wednesday = e.Wednesday,
            Thursday = e.Thursday,
            Friday = e.Friday,
            Saturday = e.Saturday,
            Sunday = e.Sunday,
            ConcurrencyToken = e.xmin.ToString()
        };
}