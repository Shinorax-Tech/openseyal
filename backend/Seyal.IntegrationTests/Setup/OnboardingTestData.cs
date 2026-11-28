using Microsoft.EntityFrameworkCore;
using Seyal.Data;
using Seyal.Domain.Entities;

namespace Seyal.IntegrationTests.Setup;

internal static class OnboardingTestData
{
    public static async Task CompleteAsync(AppDbContext db, Invitation invitation)
    {
        var organizationId = invitation.OrganizationId;
        invitation.FirstName = string.IsNullOrEmpty(invitation.FirstName) ? "Invited" : invitation.FirstName;
        invitation.LastName = string.IsNullOrEmpty(invitation.LastName) ? "Employee" : invitation.LastName;
        if (invitation.JoinedAt == null || invitation.JoinedAt == default(DateOnly))
            invitation.JoinedAt = new DateOnly(2026, 11, 15);

        if (!invitation.BranchId.HasValue)
        {
            invitation.BranchId = db.Branches.Local.FirstOrDefault(b => b.OrganizationId == organizationId)?.Id ??
                                  await db.Branches.Where(b => b.OrganizationId == organizationId)
                                          .Select(b => (Guid?)b.Id)
                                          .FirstOrDefaultAsync();

            if (!invitation.BranchId.HasValue)
            {
                var branch = new Branch { OrganizationId = organizationId, Name = "Onboarding", Code = "ONB" };
                db.Branches.Add(branch);
                invitation.BranchId = branch.Id;
            }
        }
        var department = new Department
        {
            OrganizationId = organizationId, BranchId = invitation.BranchId.Value,
            Name = $"Onboarding department {invitation.Id}"
        };
        var designation = new Designation
        {
            OrganizationId = organizationId, DepartmentId = department.Id,
            Title = $"Onboarding position {invitation.Id}"
        };
        var shift = new Shift
        {
            OrganizationId = organizationId, Name = $"Onboarding shift {invitation.Id}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };
        var week = new WorkWeekProfile { OrganizationId = organizationId, Name = $"Onboarding week {invitation.Id}" };
        db.AddRange(department, designation, shift, week);
        invitation.DepartmentId = department.Id;
        invitation.DesignationId = designation.Id;
        invitation.ShiftId = shift.Id;
        invitation.WorkWeekProfileId = week.Id;
    }
}