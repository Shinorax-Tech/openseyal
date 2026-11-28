using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Separations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Separations;

public class UpdateSeparationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateSeparation_ValidRequest_UpdatesRecordAndSyncsEmployee()
    {
        var employeeId = Guid.Empty;
        var separationId = Guid.Empty;
        var ifMatch = string.Empty;
        var originalLwd = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                ExitDate = originalLwd,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = employee.Id,
                SeparationType = SeparationType.Resignation,
                NoticeDate = originalLwd.AddDays(-30),
                LastWorkingDay = originalLwd,
                SettlementDone = false
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();

            var freshSeparation = await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == separation.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshSeparation.xmin);
            employeeId = employee.Id;
            separationId = separation.Id;
        });

        var newLwd = DateOnly.FromDateTime(DateTime.UtcNow);
        var req = new UpdateSeparationRequest
        {
            Id = separationId,
            SeparationType = SeparationType.Resignation,
            NoticeDate = originalLwd.AddDays(-30),
            LastWorkingDay = newLwd,
            SettlementDone = true,
            SettlementDate = newLwd.AddDays(1)
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PATCHAsync<UpdateSeparationEndpoint, UpdateSeparationRequest, SeparationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Id.ShouldBe(req.Id);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updatedSep = await ExecuteDbContextAsync(async db =>
                             await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == separationId));
        updatedSep.SettlementDone.ShouldBeTrue();
        updatedSep.SettlementDate.ShouldBe(req.SettlementDate);
        updatedSep.LastWorkingDay.ShouldBe(newLwd);

        var updatedEmp = await ExecuteDbContextAsync(async db =>
                             await db.Employees.AsNoTracking().FirstAsync(e => e.Id == employeeId));
        updatedEmp.ExitDate.ShouldBe(newLwd);
    }

    [Fact]
    public async Task UpdateSeparation_InvalidNoticeDate_ReturnsBadRequest()
    {
        var separationId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();

            var freshSeparation = await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == separation.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshSeparation.xmin);
            separationId = separation.Id;
        });

        var req = new UpdateSeparationRequest
        {
            Id = separationId,
            SeparationType = SeparationType.Resignation,
            LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow),
            NoticeDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10))
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateSeparationEndpoint, UpdateSeparationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Notice date cannot be after the last working day.");
    }

    [Fact]
    public async Task UpdateSeparation_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var separationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();
            separationId = separation.Id;
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var req = new UpdateSeparationRequest
        {
            Id = separationId,
            SeparationType = SeparationType.Resignation,
            LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow),
            SettlementDone = true
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateSeparationEndpoint, UpdateSeparationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}