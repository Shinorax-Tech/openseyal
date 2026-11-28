using FluentValidation;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Resignations;

public class CreateMyResignationRequest
{
    public DateOnly RequestedLastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? EmployeeComments { get; set; }
}

public class CreateMyResignationValidator : Validator<CreateMyResignationRequest>
{
    public CreateMyResignationValidator()
    {
        RuleFor(r => r.RequestedLastWorkingDay).NotEmpty();
        RuleFor(r => r.Reason).NotEmpty().MaximumLength(1024);
        RuleFor(r => r.EmployeeComments).MaximumLength(2048);
    }
}

public class CreateMyResignationEndpoint(AppDbContext db,
                                         ICurrentUserService user,
                                         TimeProvider clock,
                                         ITimezoneService timezoneService,
                                         IAttendanceTimesheetSyncService attendanceTimesheetSyncService,
                                         IStorageService storageService)
    : Endpoint<CreateMyResignationRequest, ResignationResponse>
{
    public override void Configure()
    {
        Post("me");
        Group<ResignationsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateMyResignationRequest req, CancellationToken ct)
    {
        try
        {
            var request = await ResignationWorkflow.SubmitAsync(
                              db,
                              user,
                              clock,
                              req,
                              ct,
                              timezoneService,
                              attendanceTimesheetSyncService);
            var response = await db.ResignationRequests.AsNoTracking().Where(r => r.Id == request.Id)
                                   .Select(ResignationResponse.Projection(storageService.PublicCdnPrefix))
                                   .SingleAsync(ct);
            await ApprovalResponseQueries.PopulateAsync(HttpContext, response);
            await Send.CreatedAtAsync<GetMyResignationEndpoint>(new { id = request.Id }, response, cancellation: ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(409, "An active resignation already exists.");
        }
    }
}