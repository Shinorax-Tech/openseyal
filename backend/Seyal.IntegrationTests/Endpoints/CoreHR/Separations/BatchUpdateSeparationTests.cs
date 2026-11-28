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

public class BatchUpdateSeparationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchUpdateSeparation_ValidUpdates_SucceedsAndSyncsEmployee()
    {
        var s1Id = Guid.Empty;
        var s2Id = Guid.Empty;
        var e1Id = Guid.Empty;
        var t1 = string.Empty;
        var t2 = string.Empty;
        var originalLwd1 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var originalLwd2 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u2_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.AddRange(u1, u2);

            var e1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                ExitDate = originalLwd1,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            var e2 = new Employee
            {
                UserId = u2.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                ExitDate = originalLwd2,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.AddRange(e1, e2);

            var s1 = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e1.Id, SeparationType = SeparationType.Resignation,
                LastWorkingDay = originalLwd1, SettlementDone = false
            };
            var s2 = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e2.Id, SeparationType = SeparationType.Termination,
                LastWorkingDay = originalLwd2, SettlementDone = false
            };
            db.EmployeeSeparations.AddRange(s1, s2);
            await db.SaveChangesAsync();

            var freshS1 = await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == s1.Id);
            var freshS2 = await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == s2.Id);

            s1Id = s1.Id;
            s2Id = s2.Id;
            e1Id = e1.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshS1.xmin);
            t2 = ConcurrencyTokenHelper.ToHeader(freshS2.xmin);
        });

        var newLwd1 = originalLwd1.AddDays(1);
        var settlementDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var req = new BatchUpdateSeparationRequest
        {
            Updates =
            [
                new()
                {
                    Id = s1Id, IfMatch = t1,
                    SeparationType = SeparationType.Resignation,
                    LastWorkingDay = newLwd1, SettlementDone = true, SettlementDate = settlementDate
                },
                new()
                {
                    Id = s2Id, IfMatch = t2,
                    SeparationType = SeparationType.Termination,
                    LastWorkingDay = originalLwd2, SettlementDone = true, SettlementDate = settlementDate
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateSeparationEndpoint, BatchUpdateSeparationRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);

        var updatedS1 = await ExecuteDbContextAsync(async db =>
                            await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == s1Id));
        updatedS1.SettlementDone.ShouldBeTrue();
        updatedS1.SettlementDate.ShouldBe(settlementDate);

        var updatedE1 =
            await ExecuteDbContextAsync(async db => await db.Employees.AsNoTracking().FirstAsync(e => e.Id == e1Id));
        updatedE1.ExitDate.ShouldBe(newLwd1);
    }

    [Fact]
    public async Task BatchUpdateSeparation_MixedSuccess_ReturnsPartialSuccess()
    {
        var sValidId = Guid.Empty;
        var sConcId = Guid.Empty;
        var sBadId = Guid.Empty;
        var tValid = string.Empty;
        var tBad = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var uValid = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"cv_{Guid.NewGuid():N}", Email = $"uv_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var uConc = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"cc_{Guid.NewGuid():N}", Email = $"uc_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var uBad = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"cb_{Guid.NewGuid():N}", Email = $"ub_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.AddRange(uValid, uConc, uBad);

            var eValid = new Employee
            {
                UserId = uValid.Id,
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
            var eConc = new Employee
            {
                UserId = uConc.Id,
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
            var eBad = new Employee
            {
                UserId = uBad.Id,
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
            db.Employees.AddRange(eValid, eConc, eBad);

            var sValid = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = eValid.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            var sConc = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = eConc.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            var sBad = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = eBad.Id,
                SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            db.EmployeeSeparations.AddRange(sValid, sConc, sBad);
            await db.SaveChangesAsync();

            var freshValid = await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == sValid.Id);
            var freshBad = await db.EmployeeSeparations.AsNoTracking().FirstAsync(s => s.Id == sBad.Id);

            sValidId = sValid.Id;
            sConcId = sConc.Id;
            sBadId = sBad.Id;
            tValid = ConcurrencyTokenHelper.ToHeader(freshValid.xmin);
            tBad = ConcurrencyTokenHelper.ToHeader(freshBad.xmin);
        });

        var req = new BatchUpdateSeparationRequest
        {
            Updates =
            [
                new()
                {
                    Id = sValidId, IfMatch = tValid,
                    SeparationType = SeparationType.Resignation,
                    LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow), SettlementDone = true
                }, // Index 0: OK (200)
                new()
                {
                    Id = sConcId, IfMatch = "\"999999\"", SeparationType = SeparationType.Resignation,
                    LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow), SettlementDone = true
                }, // Index 1: Concurrency Fail (412)
                new()
                {
                    Id = sBadId, IfMatch = tBad,
                    SeparationType = SeparationType.Resignation,
                    LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow),
                    NoticeDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10))
                } // Index 2: Validation Fail (Notice > LWD) (400)
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateSeparationEndpoint, BatchUpdateSeparationRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.Any(s => s.Id == sValidId).ShouldBeTrue();

        var concFail = res.Failed.First(f => f.Index == 1);
        concFail.Status.ShouldBe(412);

        var valFail = res.Failed.First(f => f.Index == 2);
        valFail.Status.ShouldBe(400);
        valFail.Errors["noticeDate"][0].ShouldContain("Notice date cannot be after the last working day");
    }
}