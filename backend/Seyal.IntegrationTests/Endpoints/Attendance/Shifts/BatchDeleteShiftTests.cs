using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class BatchDeleteShiftTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteShift_MixedSuccess_ReturnsPartialSuccess()
    {
        var sEmpty = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"B-Del-Empty-{Guid.NewGuid():N}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };
        var sOccupied = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"B-Del-Occ-{Guid.NewGuid():N}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Shifts.AddRangeAsync(sEmpty, sOccupied);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().ShiftId = sOccupied.Id;
            await db.SaveChangesAsync();
        });

        var fakeId = Guid.NewGuid();

        var request = new BatchDeleteShiftRequest
        {
            Items =
            [
                new() { Id = sEmpty.Id, IfMatch = sEmpty.xmin.ToString() },
                new() { Id = sOccupied.Id, IfMatch = sOccupied.xmin.ToString() },
                new() { Id = fakeId, IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteShiftEndpoint, BatchDeleteShiftRequest, BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.Any(s => s.Id == sEmpty.Id).ShouldBeTrue();

        var occupiedFailure = res.Failed.First(f => f.Index == 1);
        occupiedFailure.Status.ShouldBe(409);
        occupiedFailure.Errors["Employees"].ShouldContain("Cannot delete shift with active employees assigned.");

        var notFoundFailure = res.Failed.First(f => f.Index == 2);
        notFoundFailure.Status.ShouldBe(404);
        notFoundFailure.Errors["Id"].ShouldContain("Not found.");

        // Verify standard queries filter the soft-deleted shift out
        var active = await FindEntityAsync<Shift>(sEmpty.Id);
        active.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<Shift>(sEmpty.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();

        // Cleanup employee assignment to avoid leaking state to other tests
        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            cleanEmp.Assignments.Single().ShiftId = null;
            await db.SaveChangesAsync();
        });
    }
}