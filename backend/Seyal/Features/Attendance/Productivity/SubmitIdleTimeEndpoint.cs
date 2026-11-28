using FluentValidation;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Productivity.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Productivity;

public class SubmitIdleTimeRequest
{
    public DateOnly TargetDate { get; set; }
    public List<IdlePeriodRecord> IdlePeriods { get; set; } = new();
}

public class SubmitIdleTimeEndpoint(IProductivityTelemetryService telemetryService,
                                    ICurrentUserService currentUserService) : Endpoint<SubmitIdleTimeRequest>
{
    public override void Configure()
    {
        Post("idle-time");
        Group<ProductivityGroup>();
    }

    public override async Task HandleAsync(SubmitIdleTimeRequest req, CancellationToken ct)
    {
        var employeeId = currentUserService.EmployeeId;
        var organizationId = currentUserService.OrganizationId;

        if (employeeId == null || organizationId == null)
            throw new ApiException(400, "Unauthorized");

        await telemetryService.TrackIdlePeriodsAsync(employeeId.Value, req.TargetDate, req.IdlePeriods);

        await Send.OkAsync(cancellation: ct);
    }
}

public class SubmitIdleTimeValidator : Validator<SubmitIdleTimeRequest>
{
    public SubmitIdleTimeValidator()
    {
        RuleFor(x => x.IdlePeriods)
            .NotEmpty().WithMessage("IdlePeriods cannot be empty.")
            .Must(list => list.All(p => p.Start < p.End))
            .WithMessage("Start time must be strictly less than End time for all periods.");
    }
}