using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Addresses;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.Features.CoreHR.Contacts;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

[ApiResource("EmployeesQuery", Operations = ApiOps.Read)]
public class GetEmployeesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }

    /// <summary>Return direct reportees of this employee, across both relationship types by default.</summary>
    [QueryParam, ApiField(Filterable = false, Sortable = false)]
    public Guid? SupervisorId { get; set; }

    /// <summary>Restrict the relationship to Primary or Secondary. Requires SupervisorId.</summary>
    [QueryParam, ApiField(Filterable = false, Sortable = false)]
    public SupervisorType? SupervisorType { get; set; }

    /// <summary>Return employees with an active grant of this role in any scope.</summary>
    [QueryParam, ApiField(Filterable = false, Sortable = false)]
    public Guid? RoleId { get; set; }

    /// <summary>Return active employees covered by this policy after branch overrides.</summary>
    [QueryParam, ApiField(Filterable = false, Sortable = false)]
    public Guid? LeavePolicyId { get; set; }
}

public class GetEmployeesValidator : Validator<GetEmployeesRequest>
{
    public GetEmployeesValidator()
    {
        RuleFor(r => r.SupervisorId).NotEqual(Guid.Empty).When(r => r.SupervisorId.HasValue);
        RuleFor(r => r.SupervisorType).IsInEnum().When(r => r.SupervisorType.HasValue);
        RuleFor(r => r.SupervisorId).NotNull().When(r => r.SupervisorType.HasValue)
                                    .WithMessage("SupervisorId is required when SupervisorType is specified.");
        RuleFor(r => r.RoleId).NotEqual(Guid.Empty).When(r => r.RoleId.HasValue);
        RuleFor(r => r.LeavePolicyId).NotEqual(Guid.Empty).When(r => r.LeavePolicyId.HasValue);
    }
}

public class GetEmployeesEndpoint(AppDbContext dbContext,
                                  IStorageService storageService,
                                  ICurrentUserService user)
    : Endpoint<GetEmployeesRequest, Paging<EmployeeResponse>>
{
    public override void Configure()
    {
        Get("employees");
        Group<CoreHRGroup>();
        Policies(AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetEmployeesRequest req, CancellationToken ct)
    {
        var cdnPrefix = storageService.PublicCdnPrefix;
        var query = dbContext.Employees.AuthorizeScope(
            user,
            AppPermissions.EmployeesRead).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        if (req.SupervisorId.HasValue)
        {
            query = query.Where(e => e.Supervisors.Any(s =>
                s.DeletedAt == null &&
                s.Supervisor.DeletedAt == null &&
                s.SupervisorId == req.SupervisorId.Value &&
                (!req.SupervisorType.HasValue || s.Type == req.SupervisorType.Value)));
        }

        // IncludeDeleted applies to the entire SQL query, including related entities.
        // Keep role grants and effective policies active even when archived employees are requested.
        if (req.RoleId.HasValue)
        {
            query = query.Where(e => e.User.Roles.Any(g =>
                g.DeletedAt == null && g.Role.DeletedAt == null && g.RoleId == req.RoleId.Value));
        }

        if (req.LeavePolicyId.HasValue)
        {
            var date = user.ScopeDate;
            query = query.Where(e => e.Status == EmployeeStatus.Active &&
                                     e.Assignments.Any(a =>
                                         a.CancelledAt == null &&
                                         ((a.EffectiveFrom <= date &&
                                           (a.EffectiveTo == null || date < a.EffectiveTo)) ||
                                          (date < e.JoinedAt && a.EffectiveFrom == e.JoinedAt)) &&
                                         dbContext.LeavePolicies.Any(p => p.Id == req.LeavePolicyId.Value &&
                                                                          p.DeletedAt == null &&
                                                                          (p.BranchId == a.BranchId ||
                                                                           (p.BranchId == null &&
                                                                            !dbContext.LeavePolicies.Any(o =>
                                                                                o.DeletedAt == null &&
                                                                                o.Type == p.Type &&
                                                                                o.BranchId == a.BranchId))))));
        }

        var projectedQuery = query.Select(e => new EmployeeResponse
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            UserId = e.UserId,
            EmployeeCode = e.EmployeeCode,
            FirstName = e.User.FirstName,
            LastName = e.User.LastName,
            Email = e.User.Email,
            Roles = e.User.Roles.Where(ur => ur.DeletedAt == null).Select(ur => ur.Role.Name).ToList(),
            ProfileImageUrl = e.ProfileImage != null ? cdnPrefix + e.ProfileImage.ObjectKey : null,
            ProfileImageConcurrencyToken = e.ProfileImage != null ? e.ProfileImage.xmin.ToString() : null,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.Department != null ? e.Department.Name : null,
            DesignationId = e.DesignationId,
            DesignationTitle = e.Designation != null ? e.Designation.Title : null,
            BranchId = e.BranchId,
            BranchName = e.Branch != null ? e.Branch.Name : null,
            Supervisors = e.Supervisors.Select(s => new SupervisorSummary(
                s.SupervisorId,
                s.Supervisor.User.FirstName + " " + s.Supervisor.User.LastName,
                s.Type)).ToList(),
            WorkWeekProfileId = e.WorkWeekProfileId,
            WorkWeekProfileName = e.WorkWeekProfile != null ? e.WorkWeekProfile.Name : null,
            ShiftId = e.ShiftId,
            ShiftName = e.Shift != null ? e.Shift.Name : null,
            NumberOfChildren = e.NumberOfChildren,
            IsSpeciallyAbled = e.IsSpeciallyAbled,
            DateOfBirth = e.DateOfBirth,
            Status = e.Status,
            JoinedAt = e.JoinedAt,
            ExitDate = e.ExitDate,
            Contact = e.Contact != null
                          ? new ContactDto
                          {
                              DeletedAt = e.Contact.DeletedAt,
                              Phone = e.Contact.Phone,
                              AlternatePhone = e.Contact.AlternatePhone,
                              Email = e.Contact.Email,
                              ConcurrencyToken = e.Contact.xmin.ToString()
                          }
                          : null,
            Address = e.Address != null
                          ? new AddressDto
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
                          }
                          : null,
            BankDetail = e.BankDetails.Where(b => b.EffectiveTo == null).Select(b => new BankDetailDto
            {
                DeletedAt = b.DeletedAt,
                BankName = b.BankName,
                AccountNumber = b.AccountNumber,
                BankRoutingCode = b.BankRoutingCode,
                NationalTaxId = b.NationalTaxId,
                ConcurrencyToken = b.xmin.ToString()
            }).FirstOrDefault(),
            SeparationDetails = e.EmployeeSeparations
                                 .OrderByDescending(s => s.CreatedAt)
                                 .Select(s => new SeparationDetailsDto
                                 {
                                     DeletedAt = s.DeletedAt,
                                     Id = s.Id,
                                     SeparationType = s.SeparationType,
                                     NoticeDate = s.NoticeDate,
                                     LastWorkingDay = s.LastWorkingDay,
                                     Reason = s.Reason,
                                     SettlementDone = s.SettlementDone,
                                     SettlementDate = s.SettlementDate
                                 })
                                 .FirstOrDefault(),
            ConcurrencyToken = e.xmin.ToString()
        });

        var result = await projectedQuery.GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}