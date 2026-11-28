using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Employees;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class BatchUpdateEmployeeRolesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchUpdateEmployeeRoles_ValidUpdates_Succeeds()
    {
        var u1Id = Guid.NewGuid();
        var u2Id = Guid.NewGuid();
        var e1Id = Guid.Empty;
        var e2Id = Guid.Empty;
        var r1Id = Guid.Empty;
        var r2Id = Guid.Empty;
        var t1 = string.Empty;
        var t2 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var r1 = new Role { OrganizationId = DefaultOrganizationId, Name = $"B_R1_{Guid.NewGuid():N}" };
            var r2 = new Role { OrganizationId = DefaultOrganizationId, Name = $"B_R2_{Guid.NewGuid():N}" };
            await db.Roles.AddRangeAsync(r1, r2);

            var u1 = new User
            {
                Id = u1Id, ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = u2Id, ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u2_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            await db.Users.AddRangeAsync(u1, u2);

            var e1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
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
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            await db.Employees.AddRangeAsync(e1, e2);
            await db.SaveChangesAsync();

            var freshE1 = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            var freshE2 = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == e2.Id);

            e1Id = e1.Id;
            e2Id = e2.Id;
            r1Id = r1.Id;
            r2Id = r2.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
            t2 = ConcurrencyTokenHelper.ToHeader(freshE2.xmin);
        });

        var req = new BatchUpdateEmployeeRolesRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id, IfMatch = t1, Assignments = [new(r1Id, null), new(r2Id, null)]
                },
                new()
                {
                    Id = e2Id, IfMatch = t2, Assignments = [new(r2Id, null)]
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateEmployeeRolesEndpoint, BatchUpdateEmployeeRolesRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);

        var e1Roles =
            await ExecuteDbContextAsync(async db => await db.UserRoles.Where(ur => ur.UserId == u1Id).ToListAsync());
        e1Roles.Count.ShouldBe(2);

        var e2Roles =
            await ExecuteDbContextAsync(async db => await db.UserRoles.Where(ur => ur.UserId == u2Id).ToListAsync());
        e2Roles.Count.ShouldBe(1);
        e2Roles.First().RoleId.ShouldBe(r2Id);

        foreach (var success in res.Successful)
        {
            var employee = await FindEntityAsync<Employee>(success.Id);
            employee.ShouldNotBeNull();
            success.ConcurrencyToken.ShouldBe(employee.xmin.ToString());
        }
        res.Successful.Single(s => s.Id == e1Id).ConcurrencyToken.ShouldNotBe(t1.Trim('"'));
        req.Updates =
        [
            new()
            {
                Id = e1Id, IfMatch = res.Successful.Single(s => s.Id == e1Id).ConcurrencyToken!,
                Assignments = [new(r2Id, null)]
            }
        ];
        var (followUpRsp, followUpRes) = await CreateIdempotentClient()
                                             .PATCHAsync<BatchUpdateEmployeeRolesEndpoint,
                                                 BatchUpdateEmployeeRolesRequest, BatchOperationResponse>(req);
        followUpRsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        followUpRes.Failed.ShouldBeEmpty();
        followUpRes.Successful.ShouldHaveSingleItem().Id.ShouldBe(e1Id);
    }

    [Fact]
    public async Task BatchUpdateEmployeeRoles_MixedSuccess_ReturnsPartialSuccess()
    {
        var organizationId = DefaultOrganizationId;
        var ownerId = DefaultUserId;
        var ownerEmployeeId = DefaultEmployeeId;

        var rValidId = Guid.Empty;
        var eValidId = Guid.Empty;
        var eConcId = Guid.Empty;
        var eBadRoleId = Guid.Empty;
        var tOwner = string.Empty;
        var tValid = string.Empty;
        var tBadRole = string.Empty;

        await ExecuteDbContextAsync(
            async db =>
            {
                var rValid = new Role { OrganizationId = organizationId, Name = $"B_RValid_{Guid.NewGuid():N}" };
                db.Roles.Add(rValid);

                var uValid = new User
                {
                    Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                    OrganizationId = organizationId
                };
                var uConc = new User
                {
                    Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"uc_{Guid.NewGuid():N}@test.com",
                    OrganizationId = organizationId
                };
                var uBadRole = new User
                {
                    Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"ub_{Guid.NewGuid():N}@test.com",
                    OrganizationId = organizationId
                };
                await db.Users.AddRangeAsync(uValid, uConc, uBadRole);

                var eValid = new Employee
                    { UserId = uValid.Id, OrganizationId = organizationId, Status = EmployeeStatus.Active };
                var eConc = new Employee
                    { UserId = uConc.Id, OrganizationId = organizationId, Status = EmployeeStatus.Active };
                var eBadRole = new Employee
                    { UserId = uBadRole.Id, OrganizationId = organizationId, Status = EmployeeStatus.Active };
                await db.Employees.AddRangeAsync(eValid, eConc, eBadRole);
                await db.SaveChangesAsync();

                var freshOwner = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == ownerEmployeeId);
                var freshValid = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == eValid.Id);
                var freshBadRole = await db.Employees.AsNoTracking().FirstAsync(e => e.Id == eBadRole.Id);

                rValidId = rValid.Id;
                eValidId = eValid.Id;
                eConcId = eConc.Id;
                eBadRoleId = eBadRole.Id;
                tOwner = ConcurrencyTokenHelper.ToHeader(freshOwner.xmin);
                tValid = ConcurrencyTokenHelper.ToHeader(freshValid.xmin);
                tBadRole = ConcurrencyTokenHelper.ToHeader(freshBadRole.xmin);
            },
            organizationId);

        var req = new BatchUpdateEmployeeRolesRequest
        {
            Updates =
            [
                new()
                {
                    Id = eValidId, IfMatch = tValid, Assignments = [new(rValidId, null)]
                }, // Index 0: OK (200)
                new()
                {
                    Id = eConcId, IfMatch = "\"999999\"", Assignments = [new(rValidId, null)]
                }, // Index 1: Concurrency Fail (412)
                new()
                {
                    Id = eBadRoleId, IfMatch = tBadRole,
                    Assignments = [new(Guid.NewGuid(), null)]
                }, // Index 2: Invalid Role (400)
                new()
                {
                    Id = ownerEmployeeId, IfMatch = tOwner, Assignments = []
                } // Index 3: Admin Lockout (409)
            ]
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", ownerId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", organizationId.ToString());
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateEmployeeRolesEndpoint, BatchUpdateEmployeeRolesRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(4);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(3);

        res.Successful.Any(s => s.Id == eValidId).ShouldBeTrue();

        var concFail = res.Failed.First(f => f.Index == 1);
        concFail.Status.ShouldBe(412);

        var badRoleFail = res.Failed.First(f => f.Index == 2);
        badRoleFail.Status.ShouldBe(400);

        var adminFail = res.Failed.First(f => f.Index == 3);
        adminFail.Status.ShouldBe(409);
        adminFail.Errors["Assignments"][0].ShouldContain("Cannot remove the last active global Admin.");
    }
}