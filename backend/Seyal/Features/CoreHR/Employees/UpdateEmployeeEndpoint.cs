using System.Text.Json.Serialization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR.Addresses;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

public class UpdateEmployeeRequest
{
    private DateOnly? _dateOfBirth;
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string? EmployeeCode { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    public int NumberOfChildren { get; set; }
    public bool IsSpeciallyAbled { get; set; }

    public DateOnly? DateOfBirth
    {
        get => _dateOfBirth;
        set
        {
            _dateOfBirth = value;
            DateOfBirthSpecified = true;
        }
    }

    [JsonIgnore]
    public bool DateOfBirthSpecified { get; private set; }

    public DateOnly? JoinedAt { get; set; }

    public EmployeeStatus Status { get; set; }
}

public class UpdateEmployeeValidator : Validator<UpdateEmployeeRequest>
{
    public UpdateEmployeeValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.EmployeeCode)
            .MaximumLength(64).WithMessage("EmployeeCode cannot exceed 64 characters.");

        RuleFor(x => x.FirstName)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("First name cannot be blank.")
            .MaximumLength(256)
            .When(x => x.FirstName != null);

        RuleFor(x => x.LastName)
            .MaximumLength(256);

        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid status selected.");

        RuleFor(x => x.NumberOfChildren)
            .GreaterThanOrEqualTo(0).WithMessage("Number of children cannot be negative.");

        RuleFor(x => x.DateOfBirth)
            .Must(d => !d.HasValue || d.Value != default)
            .WithMessage("Date of birth cannot be 0001-01-01.")
            .Must(d => !d.HasValue || d.Value <= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            .WithMessage("Date of birth cannot be in the future.");

        RuleFor(x => x.JoinedAt)
            .Must(d => !d.HasValue || d.Value != default)
            .WithMessage("Joined date cannot be 0001-01-01.");
    }
}

public class UpdateEmployeeEndpoint(AppDbContext dbContext,
                                    IEmployeeCodeGeneratorService codeGenerator,
                                    ICurrentUserService currentUser,
                                    IStorageService storageService)
    : Endpoint<UpdateEmployeeRequest, EmployeeResponse, UpdateEmployeeMapper>
{
    public override void Configure()
    {
        Patch("employees/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpdateEmployeeRequest req, CancellationToken ct)
    {
        await using var hierarchyTransaction = await dbContext.Database.BeginTransactionAsync(ct);
        await HierarchyIntegrity.LoadAsync(dbContext, true, ct);

        var employee = await dbContext.Employees.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.EmployeesManage)
                                      .Include(e => e.User)
                                      .ThenInclude(u => u.ProfileImage)
                                      .Include(e => e.User)
                                      .ThenInclude(u => u.Roles.Where(ur => ur.DeletedAt == null))
                                      .ThenInclude(ur => ur.Role)
                                      .Include(e => e.Department)
                                      .Include(e => e.Designation)
                                      .Include(e => e.Branch)
                                      .Include(e => e.Supervisors).ThenInclude(s => s.Supervisor)
                                      .ThenInclude(s => s.User)
                                      .Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Shift)
                                      .Include(e => e.ProfileImage)
                                      .Include(e => e.Address)
                                      .Include(e => e.Assignments)
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (employee.Status == EmployeeStatus.Separated && req.Status != EmployeeStatus.Separated)
        {
            AddError(r => r.Status, "Cannot reactivate a separated employee here. Use the Restore endpoint.");
            ThrowIfAnyErrors(409);
        }

        if (employee.Status != EmployeeStatus.Separated && req.Status == EmployeeStatus.Separated)
        {
            AddError(r => r.Status, "Cannot separate an employee here. Use the Terminate endpoint.");
            ThrowIfAnyErrors(409);
        }

        dbContext.RequireVersion(employee, req.IfMatch);

        var requestedCode = string.IsNullOrWhiteSpace(req.EmployeeCode) ? null : req.EmployeeCode.Trim();

        if (req.JoinedAt.HasValue &&
            req.JoinedAt.Value != employee.JoinedAt &&
            !await EmployeeJoinDateCorrection.TryApplyAsync(dbContext, employee, req.JoinedAt.Value, ct))
        {
            throw new ApiException(
                409,
                "Joined date cannot be changed because the initial assignment or recorded history conflicts.");
        }

        if (requestedCode != null && !string.Equals(employee.EmployeeCode, requestedCode, StringComparison.Ordinal))
        {
            if (await EmployeeCodeAvailability.IsInUseAsync(dbContext, employee.Id, requestedCode, ct))
                throw new ApiException(409, "Employee code is already assigned or reserved.");

            employee.EmployeeCode = requestedCode;
        }
        else if (employee.EmployeeCode == null && employee.BranchId.HasValue)
        {
            employee.EmployeeCode = await codeGenerator.GenerateNextCodeAsync(
                                        employee.OrganizationId,
                                        employee.BranchId.Value,
                                        employee.JoinedAt,
                                        ct);
        }

        Map.UpdateEntity(req, employee);

        // A name-only change must still participate in employee concurrency.
        var userEntry = dbContext.Entry(employee.User);
        if (userEntry.Property(u => u.FirstName).IsModified || userEntry.Property(u => u.LastName).IsModified)
            dbContext.Entry(employee).Property(e => e.UpdatedAt).IsModified = true;

        await dbContext.SaveChangesAsync(ct);
        await hierarchyTransaction.CommitAsync(ct);

        var response = Map.FromEntity(
            employee,
            storageService.GetPublicUrl(employee.ProfileImage?.ObjectKey));
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateEmployeeMapper : Mapper<UpdateEmployeeRequest, EmployeeResponse, Employee>
{
    public override Employee UpdateEntity(UpdateEmployeeRequest r, Employee employee)
    {
        if (r.FirstName != null)
            employee.User.FirstName = r.FirstName.Trim();
        if (r.LastName != null)
            employee.User.LastName = r.LastName.Trim();

        employee.NumberOfChildren = r.NumberOfChildren;
        employee.IsSpeciallyAbled = r.IsSpeciallyAbled;
        if (r.DateOfBirthSpecified)
            employee.DateOfBirth = r.DateOfBirth;
        if (r.JoinedAt.HasValue)
            employee.JoinedAt = r.JoinedAt.Value;

        employee.Status = r.Status;

        return employee;
    }

    public EmployeeResponse FromEntity(Employee e, string? profileImageUrl)
    {
        return new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            UserId = e.UserId,
            EmployeeCode = e.EmployeeCode,
            FirstName = e.User.FirstName,
            LastName = e.User.LastName,
            Email = e.User.Email,
            Roles = e.User.Roles.Where(ur => ur.DeletedAt == null).Select(ur => ur.Role.Name)
                     .ToList(),
            ProfileImageUrl = profileImageUrl,
            ProfileImageConcurrencyToken = e.ProfileImage?.xmin.ToString(),
            Address = e.Address == null
                          ? null
                          : new AddressDto
                          {
                              DeletedAt = e.Address.DeletedAt,
                              AddressLine = e.Address.AddressLine,
                              City = e.Address.City,
                              State = e.Address.State,
                              Zip = e.Address.Zip,
                              Country = e.Address.Country,
                              Lat = e.Address.Lat,
                              Long = e.Address.Long,
                              ConcurrencyToken = e.Address.xmin.ToString()
                          },
            DepartmentId = e.DepartmentId,
            DepartmentName = e.Department?.Name,
            DesignationId = e.DesignationId,
            DesignationTitle = e.Designation?.Title,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            Supervisors = e.Supervisors.Select(s => new SupervisorSummary(
                s.SupervisorId,
                s.Supervisor.User.FirstName + " " + s.Supervisor.User.LastName,
                s.Type)).ToList(),
            WorkWeekProfileId = e.WorkWeekProfileId,
            WorkWeekProfileName = e.WorkWeekProfile?.Name,
            ShiftId = e.ShiftId,
            ShiftName = e.Shift?.Name,
            NumberOfChildren = e.NumberOfChildren,
            IsSpeciallyAbled = e.IsSpeciallyAbled,
            DateOfBirth = e.DateOfBirth,
            JoinedAt = e.JoinedAt,
            Status = e.Status,
            ExitDate = e.ExitDate,
            ConcurrencyToken = e.xmin.ToString()
        };
    }
}