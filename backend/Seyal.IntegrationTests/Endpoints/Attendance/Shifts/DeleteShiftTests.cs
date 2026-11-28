using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class DeleteShiftTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteShift_Unassigned_SoftDeletesSuccessfully()
    {
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"DeleteMe-{Guid.NewGuid():N}",
            StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });

        var request = new DeleteShiftRequest { Id = shift.Id };
        var client = CreateIdempotentClient(shift);

        var (rsp, _) = await client.DELETEAsync<DeleteShiftEndpoint, DeleteShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify standard queries filter the soft-deleted entity out
        var hidden = await FindEntityAsync<Shift>(shift.Id);
        hidden.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<Shift>(shift.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteShift_WithAssignedEmployees_ReturnsConflict()
    {
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"Occupied-{Guid.NewGuid():N}",
            StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().ShiftId = shift.Id;
            await db.SaveChangesAsync();
        });

        var request = new DeleteShiftRequest { Id = shift.Id };
        var client = CreateIdempotentClient(shift);

        var (rsp, _) = await client.DELETEAsync<DeleteShiftEndpoint, DeleteShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("employee(s) are currently assigned to it. Reassign them first.");

        // Cleanup employee assignment to avoid leaking state to other tests
        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            cleanEmp.Assignments.Single().ShiftId = null;
            await db.SaveChangesAsync();
        });
    }
}