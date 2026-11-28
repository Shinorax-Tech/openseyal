using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR.Addresses;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

public class TerminateEmployeeRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public SeparationType SeparationType { get; set; }
    public DateOnly? NoticeDate { get; set; }
    public DateOnly LastWorkingDay { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class TerminateEmployeeValidator : Validator<TerminateEmployeeRequest>
{
    public TerminateEmployeeValidator()
    {
        RuleFor(x => x.SeparationType).IsInEnum().WithMessage("Invalid separation type.");

        RuleFor(x => x.Reason)
            .MaximumLength(1024).WithMessage("Reason cannot exceed 1024 characters.");

        RuleFor(x => x.NoticeDate)
            .LessThanOrEqualTo(x => x.LastWorkingDay)
            .When(x => x.NoticeDate.HasValue)
            .WithMessage("Notice date cannot be after the last working day.");
    }
}

public class TerminateEmployeeEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser,
                                       TimeProvider timeProvider,
                                       IStorageService storageService,
                                       IEmployeeAssignmentService assignments)
    : Endpoint<TerminateEmployeeRequest, EmployeeResponse, TerminateEmployeeMapper>
{
    public override void Configure()
    {
        Post("employees/{id}/terminate");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(TerminateEmployeeRequest req, CancellationToken ct)
    {
        var employee = await dbContext.Employees.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.EmployeesManage)
                                      .Include(e => e.User)
                                      .ThenInclude(u => u.Roles.Where(ur => ur.DeletedAt == null))
                                      .ThenInclude(ur => ur.Role)
                                      .Include(e => e.User)
                                      .ThenInclude(u => u.ProfileImage)
                                      .Include(e => e.ProfileImage)
                                      .Include(e => e.Address)
                                      .Include(e => e.Department)
                                      .Include(e => e.Designation)
                                      .Include(e => e.Branch)
                                      .Include(e => e.Supervisors).ThenInclude(s => s.Supervisor)
                                      .ThenInclude(s => s.User)
                                      .Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Shift)
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var assignment =
            await assignments.ResolveAsync(currentUser.OrganizationId!.Value, employee.Id, req.LastWorkingDay, ct) ??
            throw new ApiException(409, "A valid employee assignment is required for the exit date.");
        currentUser.EnsureScope(AppPermissions.EmployeesManage, assignment.BranchId, assignment.DepartmentId);

        dbContext.RequireVersion(employee, req.IfMatch);

        if (req.LastWorkingDay <= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            employee.Status = EmployeeStatus.Separated;

        employee.ExitDate = req.LastWorkingDay;

        var separation = Map.ToEntity(req, currentUser.OrganizationId!.Value, employee.Id, currentUser.EmployeeId);
        separation.Employee = employee;
        dbContext.EmployeeSeparations.Add(separation);

        await dbContext.SaveChangesAsync(ct);

        await new EmployeeTerminatedEvent
        {
            OrganizationId = employee.OrganizationId,
            BranchId = employee.BranchId ?? Guid.Empty,
            EmployeeId = employee.Id,
            LastWorkingDay = req.LastWorkingDay,
            Reason = req.Reason
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(
            employee,
            separation,
            storageService.GetPublicUrl(employee.ProfileImage?.ObjectKey));
        await Send.OkAsync(response, ct);
    }
}

public sealed class TerminateEmployeeMapper : Mapper<TerminateEmployeeRequest, EmployeeResponse, EmployeeSeparation>
{
    public EmployeeSeparation ToEntity(TerminateEmployeeRequest r,
                                       Guid organizationId,
                                       Guid employeeId,
                                       Guid? updatedById)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            SeparationType = r.SeparationType,
            NoticeDate = r.NoticeDate,
            LastWorkingDay = r.LastWorkingDay,
            Reason = r.Reason,
            UpdatedById = updatedById
        };

    public EmployeeResponse FromEntity(Employee employee, EmployeeSeparation separation, string? profileImageUrl)
    {
        return new()

        {
            DeletedAt = employee.DeletedAt,
            Id = employee.Id,
            UserId = employee.UserId,
            EmployeeCode = employee.EmployeeCode,
            FirstName = employee.User.FirstName,
            LastName = employee.User.LastName,
            Email = employee.User.Email,
            Roles = [.. employee.User.Roles.Where(ur => ur.DeletedAt == null).Select(ur => ur.Role.Name)],
            ProfileImageUrl = profileImageUrl,
            ProfileImageConcurrencyToken = employee.ProfileImage?.xmin.ToString(),
            Address = employee.Address == null
                          ? null
                          : new AddressDto
                          {
                              DeletedAt = employee.Address.DeletedAt,
                              AddressLine = employee.Address.AddressLine,
                              City = employee.Address.City,
                              State = employee.Address.State,
                              Zip = employee.Address.Zip,
                              Country = employee.Address.Country,
                              Lat = employee.Address.Lat,
                              Long = employee.Address.Long,
                              ConcurrencyToken = employee.Address.xmin.ToString()
                          },
            DepartmentId = employee.DepartmentId,
            DepartmentName = employee.Department?.Name,
            DesignationId = employee.DesignationId,
            DesignationTitle = employee.Designation?.Title,
            BranchId = employee.BranchId,
            BranchName = employee.Branch?.Name,
            Supervisors = employee.Supervisors.Select(s => new SupervisorSummary(
                s.SupervisorId,
                s.Supervisor.User.FirstName + " " + s.Supervisor.User.LastName,
                s.Type)).ToList(),
            WorkWeekProfileId = employee.WorkWeekProfileId,
            WorkWeekProfileName = employee.WorkWeekProfile?.Name,
            ShiftId = employee.ShiftId,
            ShiftName = employee.Shift?.Name,
            NumberOfChildren = employee.NumberOfChildren,
            IsSpeciallyAbled = employee.IsSpeciallyAbled,
            DateOfBirth = employee.DateOfBirth,
            JoinedAt = employee.JoinedAt,
            Status = employee.Status,
            ExitDate = employee.ExitDate,
            SeparationDetails = new()
            {
                Id = separation.Id,
                SeparationType = separation.SeparationType,
                NoticeDate = separation.NoticeDate,
                LastWorkingDay = separation.LastWorkingDay,
                Reason = separation.Reason,
                SettlementDone = separation.SettlementDone,
                SettlementDate = separation.SettlementDate
            },
            ConcurrencyToken = employee.xmin.ToString()
        };
    }
}