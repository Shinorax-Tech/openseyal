using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

public class CreateWorkWeekProfileRequest
{
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? Description { get; set; }

    public int[] Monday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Tuesday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Wednesday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Thursday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Friday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Saturday { get; set; } = [];
    public int[] Sunday { get; set; } = [];
}

public class CreateWorkWeekProfileValidator : Validator<CreateWorkWeekProfileRequest>
{
    public CreateWorkWeekProfileValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Profile name is required.")
            .MaximumLength(256).WithMessage("Profile name cannot exceed 256 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(1024).WithMessage("Description cannot exceed 1024 characters.");

        RuleFor(x => x.Monday).Must(WorkWeekProfileRules.BeValidOccurrences)
                              .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
        RuleFor(x => x.Tuesday).Must(WorkWeekProfileRules.BeValidOccurrences)
                               .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
        RuleFor(x => x.Wednesday).Must(WorkWeekProfileRules.BeValidOccurrences)
                                 .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
        RuleFor(x => x.Thursday).Must(WorkWeekProfileRules.BeValidOccurrences)
                                .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
        RuleFor(x => x.Friday).Must(WorkWeekProfileRules.BeValidOccurrences)
                              .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
        RuleFor(x => x.Saturday).Must(WorkWeekProfileRules.BeValidOccurrences)
                                .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
        RuleFor(x => x.Sunday).Must(WorkWeekProfileRules.BeValidOccurrences)
                              .WithMessage("Invalid occurrences array. Must be unique values between 1 and 5.");
    }
}

public class CreateWorkWeekProfileEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser)
    : Endpoint<CreateWorkWeekProfileRequest, WorkWeekProfileResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<WorkWeekProfileResponse>(201));
        Post("work-week-profiles");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.AttendanceManage);
    }

    public override async Task HandleAsync(CreateWorkWeekProfileRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.AttendanceManage, req.BranchId);
        var organizationId = currentUser.OrganizationId!.Value;

        var duplicateExists = await dbContext.WorkWeekProfiles.AuthorizeScope(
                                                 currentUser,
                                                 AppPermissions.AttendanceManage)
                                             .AnyAsync(
                                                 w => w.OrganizationId == organizationId &&
                                                      EF.Functions.ILike(w.Name, req.Name),
                                                 ct);

        if (duplicateExists)
        {
            AddError(r => r.Name, "A work week profile with this name already exists.");
            ThrowIfAnyErrors(409);
        }

        var profile = new WorkWeekProfile
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            Name = req.Name,
            BranchId = req.BranchId,
            Description = req.Description,
            Monday = req.Monday.Order().ToArray(),
            Tuesday = req.Tuesday.Order().ToArray(),
            Wednesday = req.Wednesday.Order().ToArray(),
            Thursday = req.Thursday.Order().ToArray(),
            Friday = req.Friday.Order().ToArray(),
            Saturday = req.Saturday.Order().ToArray(),
            Sunday = req.Sunday.Order().ToArray()
        };

        dbContext.WorkWeekProfiles.Add(profile);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.WorkWeekProfiles.AsNoTracking()
                                         .Where(e => e.Id == profile.Id)
                                         .Select(WorkWeekProfileResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetWorkWeekProfileEndpoint>(new { id = profile.Id }, responseDto, cancellation: ct);
    }
}