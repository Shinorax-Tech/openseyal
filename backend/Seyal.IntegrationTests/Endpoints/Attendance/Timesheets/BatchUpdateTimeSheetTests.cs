using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Timesheets;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Timesheets;

public class BatchUpdateTimeSheetTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DirectReportAndSelfBatch_UsesSameEditRule_AndRetainsPartialSuccess()
    {
        var own = new TimeSheet
            { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2026, 2, 11) };
        var report = new TimeSheet { OrganizationId = DefaultOrganizationId, Date = own.Date };
        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid():N}@test.com", FirstName = "Report", LastName = "Worker"
            };
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                UserId = user.Id,
                JoinedAt = new(2010, 1, 1),
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Users.Add(user);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            report.EmployeeId = employee.Id;
            await db.TimeSheets.AddRangeAsync(own, report);
            await db.SaveChangesAsync();
        });
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (rsp, response) =
            await client.PATCHAsync<BatchUpdateTimeSheetEndpoint, BatchUpdateTimeSheetRequest, BatchOperationResponse>(
                new()
                {
                    Updates =
                    [
                        new() { Id = own.Id, IfMatch = own.xmin.ToString(), Status = AttendanceStatus.Present },
                        new()
                        {
                            Id = report.Id, IfMatch = report.xmin.ToString(), Status = AttendanceStatus.Present,
                            HoursObserved = 6m
                        }
                    ]
                });
        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        response.Successful.Single().Id.ShouldBe(report.Id);
        response.Failed.Single().Index.ShouldBe(0);
        response.Failed.Single().Status.ShouldBe(404);
        (await FindEntityAsync<TimeSheet>(report.Id))!.HoursObserved.ShouldBe(6m);
        (await FindEntityAsync<TimeSheet>(own.Id))!.HoursObserved.ShouldBeNull();
    }

    [Fact]
    public async Task BatchUpdateTimeSheet_ValidItems_Succeeds()
    {
        var isolatedEmpId = Guid.NewGuid();
        var t1Id = Guid.Empty;
        var t2Id = Guid.Empty;
        var token1 = string.Empty;
        var token2 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"ts_b1_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = isolatedEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var t1 = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = isolatedEmpId,
                Date = new(2026, 1, 1), HoursWorked = 8m, Status = AttendanceStatus.Pending
            };
            var t2 = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = isolatedEmpId,
                Date = new(2026, 1, 2), HoursWorked = 8m, Status = AttendanceStatus.Pending
            };

            await db.TimeSheets.AddRangeAsync(t1, t2);
            await db.SaveChangesAsync();

            t1Id = t1.Id;
            t2Id = t2.Id;
            token1 = ConcurrencyTokenHelper.ToHeader(t1.xmin);
            token2 = ConcurrencyTokenHelper.ToHeader(t2.xmin);
        });

        var req = new BatchUpdateTimeSheetRequest
        {
            Updates =
            [
                new()
                {
                    Id = t1Id, IfMatch = token1,
                    Status = AttendanceStatus.Present, HoursObserved = 8m
                },
                new()
                {
                    Id = t2Id, IfMatch = token2,
                    Status = AttendanceStatus.Absent
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateTimeSheetEndpoint, BatchUpdateTimeSheetRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);
        res.Failed.Count.ShouldBe(0);

        var auditsCount = await ExecuteDbContextAsync(async db =>
                              await db.AuditLogs.CountAsync(a
                                  => a.UserId == DefaultUserId &&
                                     (a.EntityId == t1Id.ToString() || a.EntityId == t2Id.ToString())));
        auditsCount.ShouldBe(2);
    }

    [Fact]
    public async Task BatchUpdateTimeSheet_MixedSuccess_ReturnsPartialSuccess()
    {
        var isolatedEmpId = Guid.NewGuid();
        var validTsId = Guid.Empty;
        var validationTsId = Guid.Empty;
        var concurrencyTsId = Guid.Empty;

        var tokenValid = string.Empty;
        var tokenValidation = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(), Email = $"ts_b2_{Guid.NewGuid():N}@test.com", ClerkId = Guid.NewGuid().ToString()
            };
            db.Users.Add(user);
            db.Employees.Add(
                new()
                {
                    Id = isolatedEmpId,
                    OrganizationId = DefaultOrganizationId,
                    UserId = user.Id,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                        }
                    ]
                });

            var validTs = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = isolatedEmpId,
                Date = new(2026, 2, 1), HoursWorked = 8m, Status = AttendanceStatus.Pending
            };
            var validationTs = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = isolatedEmpId,
                Date = new(2026, 2, 2), HoursWorked = 8m, Status = AttendanceStatus.Pending
            };
            var concurrencyTs = new TimeSheet
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = isolatedEmpId,
                Date = new(2026, 2, 3), HoursWorked = 8m, Status = AttendanceStatus.Pending
            };

            await db.TimeSheets.AddRangeAsync(validTs, validationTs, concurrencyTs);
            await db.SaveChangesAsync();

            validTsId = validTs.Id;
            validationTsId = validationTs.Id;
            concurrencyTsId = concurrencyTs.Id;

            tokenValid = ConcurrencyTokenHelper.ToHeader(validTs.xmin);
            tokenValidation = ConcurrencyTokenHelper.ToHeader(validationTs.xmin);
        });

        var req = new BatchUpdateTimeSheetRequest
        {
            Updates =
            [
                new()
                {
                    Id = validTsId, IfMatch = tokenValid,
                    Status = AttendanceStatus.Present
                },
                new()
                {
                    Id = validationTsId, IfMatch = tokenValidation,
                    Status = AttendanceStatus.Present, HoursObserved = 25m
                }, // Invalid Hours
                new()
                {
                    Id = concurrencyTsId, IfMatch = ConcurrencyTokenHelper.ToHeader(999999),
                    Status = AttendanceStatus.Present
                } // Invalid token
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateTimeSheetEndpoint, BatchUpdateTimeSheetRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.Any(s => s.Id == validTsId).ShouldBeTrue();

        var validationFail = res.Failed.First(f => f.Index == 1);
        validationFail.Status.ShouldBe(400);

        var concurrencyFail = res.Failed.First(f => f.Index == 2);
        concurrencyFail.Status.ShouldBe(412);
    }
}