using Seyal.Domain.Entities;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class EmployeeAssignmentStateTests
{
    [Fact]
    public void Organization_RefreshesDateWhenInstantTimezoneOrOverrideChanges()
    {
        var day = new DateOnly(2030, 1, 10);
        var previous = new EmployeeAssignment { EffectiveFrom = day.AddDays(-1), EffectiveTo = day };
        var current = new EmployeeAssignment { EffectiveFrom = day };
        var employee = new Employee
        {
            JoinedAt = day.AddDays(-1),
            AssignmentInstant = new(2030, 1, 9, 20, 0, 0, TimeSpan.Zero),
            Assignments = [previous, current]
        };

        Should.Throw<InvalidOperationException>(() => employee.CurrentAssignment)
              .Message.ShouldContain("Organization");

        // Organization navigation may be populated after EF materializes the employee.
        employee.Organization = new() { Timezone = "Asia/Kolkata" };
        employee.CurrentAssignment.ShouldBeSameAs(current);
        employee.Organization.Timezone = "UTC";
        employee.CurrentAssignment.ShouldBeSameAs(previous);

        employee.AssignmentInstant = employee.AssignmentInstant.AddHours(4);
        employee.CurrentAssignment.ShouldBeSameAs(current);
        employee.AssignmentDateOverride = day.AddDays(-1);
        employee.CurrentAssignment.ShouldBeSameAs(previous);
        employee.AssignmentDateOverride = day;
        employee.CurrentAssignment.ShouldBeSameAs(current);
        employee.AssignmentDateOverride = null;
        employee.CurrentAssignment.ShouldBeSameAs(current);
    }

    [Fact]
    public void Organization_ReflectsAssignmentChangesAfterDateIsCached()
    {
        var day = new DateOnly(2030, 1, 10);
        var initial = new EmployeeAssignment { EffectiveFrom = day };
        var employee = new Employee
        {
            JoinedAt = day,
            Organization = new() { Timezone = "UTC" },
            AssignmentInstant = new(2030, 1, 10, 12, 0, 0, TimeSpan.Zero)
        };

        employee.CurrentAssignment.ShouldBeNull();
        employee.Assignments.Add(initial);
        employee.CurrentAssignment.ShouldBeSameAs(initial);
        initial.EffectiveTo = day;
        employee.CurrentAssignment.ShouldBeNull();
        initial.EffectiveTo = null;
        initial.CancelledAt = new DateTime(2030, 1, 10);
        employee.CurrentAssignment.ShouldBeNull();
        var replacement = new EmployeeAssignment { EffectiveFrom = day };
        employee.Assignments = [replacement];
        employee.CurrentAssignment.ShouldBeSameAs(replacement);
    }

    [Fact]
    public void Organization_UsesOnlyTheEffectiveAssignment()
    {
        var day = new DateOnly(2030, 1, 10);
        var branch = new Branch();
        var department = new Department();
        var designation = new Designation();
        var shift = new Shift();
        var profile = new WorkWeekProfile();
        var current = new EmployeeAssignment
        {
            EffectiveFrom = day, EffectiveTo = day.AddDays(10),
            BranchId = branch.Id, Branch = branch,
            DepartmentId = department.Id, Department = department,
            DesignationId = designation.Id, Designation = designation,
            ShiftId = shift.Id, Shift = shift,
            WorkWeekProfileId = profile.Id, WorkWeekProfile = profile
        };
        var employee = new Employee
        {
            JoinedAt = day.AddDays(-10), AssignmentDateOverride = day,
            Assignments =
            [
                new() { EffectiveFrom = day.AddDays(-10), EffectiveTo = day, BranchId = Guid.NewGuid() },
                current,
                new() { EffectiveFrom = day.AddDays(10), BranchId = Guid.NewGuid() },
                new() { EffectiveFrom = day, CancelledAt = new DateTime(2030, 1, 9), BranchId = Guid.NewGuid() }
            ]
        };

        employee.BranchId.ShouldBe(branch.Id);
        employee.Branch.ShouldBeSameAs(branch);
        employee.DepartmentId.ShouldBe(department.Id);
        employee.Department.ShouldBeSameAs(department);
        employee.DesignationId.ShouldBe(designation.Id);
        employee.Designation.ShouldBeSameAs(designation);
        employee.ShiftId.ShouldBe(shift.Id);
        employee.Shift.ShouldBeSameAs(shift);
        employee.WorkWeekProfileId.ShouldBe(profile.Id);
        employee.WorkWeekProfile.ShouldBeSameAs(profile);
    }

    [Fact]
    public void ScheduledHire_DisplaysInitialAssignmentButWorkDateResolutionStaysStrict()
    {
        var joining = new DateOnly(2030, 1, 10);
        var initial = new EmployeeAssignment { EffectiveFrom = joining, BranchId = Guid.NewGuid() };
        var employee = new Employee
        {
            JoinedAt = joining,
            Organization = new() { Timezone = "UTC" },
            AssignmentInstant = new(2030, 1, 9, 12, 0, 0, TimeSpan.Zero),
            Assignments = [initial]
        };

        employee.BranchId.ShouldBe(initial.BranchId);
        employee.AssignmentDateOverride = joining.AddDays(-1);
        employee.BranchId.ShouldBeNull();
        employee.AssignmentDateOverride = joining;
        employee.BranchId.ShouldBe(initial.BranchId);

        initial.EffectiveTo = joining.AddDays(1);
        employee.AssignmentDateOverride = joining.AddDays(1);
        employee.CurrentAssignment.ShouldBeNull();
        employee.BranchId.ShouldBeNull();
    }

    [Fact]
    public void UnassignedEmployee_HasNoOrganization()
    {
        var employee = new Employee();

        employee.CurrentAssignment.ShouldBeNull();
        employee.BranchId.ShouldBeNull();
        employee.Branch.ShouldBeNull();
        employee.DepartmentId.ShouldBeNull();
        employee.Department.ShouldBeNull();
        employee.DesignationId.ShouldBeNull();
        employee.Designation.ShouldBeNull();
        employee.ShiftId.ShouldBeNull();
        employee.Shift.ShouldBeNull();
        employee.WorkWeekProfileId.ShouldBeNull();
        employee.WorkWeekProfile.ShouldBeNull();
    }
}