using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Addresses;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.Features.CoreHR.Contacts;

namespace Seyal.Features.CoreHR.Employees;

public static class EmployeeResponseProjection
{
    public static Expression<Func<Employee, EmployeeResponse>> Selector(string cdnPrefix)
        => e => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            UserId = e.UserId,
            EmployeeCode = e.EmployeeCode,
            FirstName = e.User.FirstName,
            LastName = e.User.LastName,
            Email = e.User.Email,
            RoleAssignments = e.User.Roles.Where(g => g.DeletedAt == null && g.Role.DeletedAt == null)
                               .Select(g => new RoleAssignmentResponse(
                                   g.Id,
                                   g.RoleId,
                                   g.Role.Name,
                                   g.BranchId,
                                   g.Branch != null ? g.Branch.Name : null,
                                   g.xmin.ToString(),
                                   g.DepartmentId,
                                   g.Department != null ? g.Department.Name : null,
                                   g.DirectReportsOnly)).ToList(),
            Roles = e.User.Roles.Where(ur => ur.DeletedAt == null)
                     .Select(ur => ur.Role.Name).Distinct().ToList(),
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
            WorkWeekProfileName =
                e.WorkWeekProfile != null ? e.WorkWeekProfile.Name : null,
            ShiftId = e.ShiftId,
            ShiftName = e.Shift != null ? e.Shift.Name : null,
            NumberOfChildren = e.NumberOfChildren,
            IsSpeciallyAbled = e.IsSpeciallyAbled,
            DateOfBirth = e.DateOfBirth,
            Gender = e.Gender, MaritalStatus = e.MaritalStatus,
            EmergencyContactName = e.EmergencyContactName, EmergencyContactPhone = e.EmergencyContactPhone,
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
            BankDetail = e.BankDetails.Where(b => b.EffectiveTo == null).Select(b
                => new BankDetailDto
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
        };
}