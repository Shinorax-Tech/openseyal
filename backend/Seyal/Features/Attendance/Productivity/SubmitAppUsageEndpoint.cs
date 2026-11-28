using FluentValidation;
using Seyal.Features.Attendance.Productivity.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Productivity;

public class SubmitAppUsageRequest
{
    public DateOnly TargetDate { get; set; }
    public Dictionary<string, int> AppUsage { get; set; } = new();
}

public class SubmitAppUsageEndpoint(IProductivityTelemetryService telemetryService,
                                    ICurrentUserService currentUserService) : Endpoint<SubmitAppUsageRequest>
{
    public override void Configure()
    {
        Post("app-usage");
        Group<ProductivityGroup>();
    }

    public override async Task HandleAsync(SubmitAppUsageRequest req, CancellationToken ct)
    {
        var employeeId = currentUserService.EmployeeId;
        var organizationId = currentUserService.OrganizationId;

        if (employeeId == null || organizationId == null)
            throw new ApiException(400, "Unauthorized");

        await telemetryService.TrackAppUsageAsync(employeeId.Value, req.TargetDate, req.AppUsage);

        await Send.OkAsync(cancellation: ct);
    }
}

public class SubmitAppUsageValidator : Validator<SubmitAppUsageRequest>
{
    public SubmitAppUsageValidator()
    {
        RuleFor(x => x.AppUsage)
            .NotEmpty().WithMessage("AppUsage cannot be empty.")
            .Must(dict => dict.Values.All(v => v > 0)).WithMessage("All tracked seconds must be greater than 0.");
    }
}