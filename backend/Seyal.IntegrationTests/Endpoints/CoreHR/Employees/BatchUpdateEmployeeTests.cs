using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Employees;
using Seyal.Features.CoreHR.Employees.Supervisors;
using Seyal.Features.Identity.Profile;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class BatchUpdateEmployeeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchUpdateEmployee_ValidUpdates_Succeeds()
    {
        var e1Id = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u1);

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
            db.Employees.Add(e1);
            await db.SaveChangesAsync();

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            e1Id = e1.Id;
            token = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
        });

        var request = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id,
                    IfMatch = token,
                    Status = EmployeeStatus.Inactive,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Successful.Count.ShouldBe(1);

        var updated =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1Id));
        updated.Status.ShouldBe(EmployeeStatus.Inactive);
    }

    [Fact]
    public async Task BatchUpdateEmployee_CycleDetection_ReturnsPartialSuccess()
    {
        var e1Id = Guid.Empty;
        var e3Id = Guid.Empty;
        var t1 = string.Empty;
        var t3 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Setup E1 -> E2 -> E3
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c1_{Guid.NewGuid():N}", Email = $"c1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c2_{Guid.NewGuid():N}", Email = $"c2_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u3 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c3_{Guid.NewGuid():N}", Email = $"c3_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            await db.Users.AddRangeAsync(u1, u2, u3);
            await db.SaveChangesAsync();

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
            db.Employees.Add(e1);
            await db.SaveChangesAsync();

            var e2 = new Employee
            {
                UserId = u2.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = e1.Id }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(e2);
            await db.SaveChangesAsync();

            var e3 = new Employee
            {
                UserId = u3.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = e2.Id }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(e3);
            await db.SaveChangesAsync();

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            var freshE3 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e3.Id);

            e1Id = e1.Id;
            e3Id = e3.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
            t3 = ConcurrencyTokenHelper.ToHeader(freshE3.xmin);
        });

        var req = new BatchUpdateSupervisorsRequest
        {
            Items =
            [
                new()
                {
                    Id = e1Id, IfMatch = t1, Supervisors = [new(e3Id, SupervisorType.Primary)]
                }, // Cycle!
                new()
                {
                    Id = e3Id, IfMatch = t3
                } // Valid
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateSupervisorsEndpoint, BatchUpdateSupervisorsRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.Any(s => s.Id == e3Id).ShouldBeTrue();
        var failure = res.Failed.First(f => f.Index == 0);
        failure.Status.ShouldBe(409);
        failure.Errors["Item"].Single().ShouldContain("Circular");
    }

    [Fact]
    public async Task BatchUpdateEmployee_ConcurrencyFailure_ReturnsPartialSuccess()
    {
        var e1Id = Guid.Empty;
        var e2Id = Guid.Empty;
        var t1 = string.Empty;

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

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);

            e1Id = e1.Id;
            e2Id = e2.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
        });

        var req = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id, IfMatch = t1,
                    Status = EmployeeStatus.Inactive,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
                },
                new()
                {
                    Id = e2Id, IfMatch = "\"999999\"", Status = EmployeeStatus.Inactive,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.Any(s => s.Id == e1Id).ShouldBeTrue();
        res.Failed.First(f => f.Index == 1).Status.ShouldBe(412);
    }

    [Fact]
    public async Task BatchUpdateEmployee_InvalidDemographics_ReturnsPartialSuccess()
    {
        var e1Id = Guid.Empty;
        var e2Id = Guid.Empty;
        var t1 = string.Empty;
        var t2 = string.Empty;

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

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            var freshE2 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e2.Id);

            e1Id = e1.Id;
            e2Id = e2.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
            t2 = ConcurrencyTokenHelper.ToHeader(freshE2.xmin);
        });

        var req = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id,
                    IfMatch = t1,
                    Status = EmployeeStatus.Active,
                    JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
                    NumberOfChildren = -1, // Invalid
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
                },
                new()
                {
                    Id = e2Id,
                    IfMatch = t2,
                    Status = EmployeeStatus.Active,
                    JoinedAt = default,                                              // Invalid
                    DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)) // Invalid
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (httpRsp, batchRes) =
            await client
                .PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(req);

        httpRsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        batchRes.ShouldNotBeNull();
        batchRes.Successful.Count.ShouldBe(0);
        batchRes.Failed.Count.ShouldBe(2);

        var fail1 = batchRes.Failed.First(f => f.Index == 0);
        fail1.Status.ShouldBe(400);
        fail1.Errors["numberOfChildren"].ShouldContain("Cannot be negative.");

        var fail2 = batchRes.Failed.First(f => f.Index == 1);
        fail2.Status.ShouldBe(400);
        fail2.Errors["dateOfBirth"].ShouldContain("Cannot be in the future.");
        fail2.Errors["joinedAt"].ShouldContain("Joined date is required.");
    }

    [Fact]
    public async Task BatchUpdateEmployee_AssignCodesForAssignedBranches_Succeeds()
    {
        var e1Id = Guid.Empty;
        var e2Id = Guid.Empty;
        var bId = Guid.Empty;
        var t1 = string.Empty;
        var t2 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Batch Emp Branch",
                Code = "BEB",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);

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
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = branch.Id
                    }
                ]
            };
            db.Employees.AddRange(e1, e2);
            await db.SaveChangesAsync();

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            var freshE2 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e2.Id);

            e1Id = e1.Id;
            e2Id = e2.Id;
            bId = branch.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
            t2 = ConcurrencyTokenHelper.ToHeader(freshE2.xmin);
        });

        var req = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id,
                    IfMatch = t1,
                    EmployeeCode = "MANUAL-E1",
                    Status = EmployeeStatus.Active,
                    JoinedAt = new(2026, 1, 1),
                    DateOfBirth = new(2000, 1, 1)
                },
                new()
                {
                    Id = e2Id,
                    IfMatch = t2,
                    Status = EmployeeStatus.Active,
                    JoinedAt = new(2026, 1, 1),
                    DateOfBirth = new(2000, 1, 1)
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(
                req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(2);

        var updatedE1 =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1Id));
        updatedE1.EmployeeCode.ShouldBe("MANUAL-E1");

        var updatedE2 =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e2Id));
        updatedE2.EmployeeCode.ShouldBe("BEB-0001");
        updatedE2.BranchId.ShouldBe(bId);
    }

    [Fact]
    public async Task BatchUpdateEmployee_NameOnlyPatch_UpdatesEmployeeAndMe_AndRejectsStaleToken()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        var originalToken = employee.xmin.ToString();
        var (response, result) = await PatchIdentityAsync(employee, "  New  ", "");
        response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.Failed.ShouldBeEmpty();
        var updatedToken = result.Successful.Single().ConcurrencyToken;
        updatedToken.ShouldNotBeNullOrWhiteSpace();
        updatedToken.ShouldNotBe(originalToken);

        using var manager = CreateClient();
        var (detail, profile) =
            await manager.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(
                new() { Id = employee.Id });
        detail.StatusCode.ShouldBe(HttpStatusCode.OK);
        profile.FirstName.ShouldBe("New");
        profile.LastName.ShouldBeEmpty();
        profile.EmployeeCode.ShouldBe(employee.EmployeeCode);
        profile.ConcurrencyToken.ShouldBe(updatedToken);

        using var employeeClient = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", employee.UserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", employee.Id.ToString());
        });
        var (meResponse, me) = await employeeClient.GETAsync<GetMeEndpoint, MeResponse>();
        meResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        me.FirstName.ShouldBe("New");
        me.LastName.ShouldBeEmpty();
        me.ConcurrencyToken.ShouldBe(updatedToken);

        var (stale, staleResult) = await PatchIdentityAsync(employee, "Stale");
        stale.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        staleResult.Successful.ShouldBeEmpty();
        staleResult.Failed.Single().Status.ShouldBe(412);
    }

    [Fact]
    public async Task BatchUpdateEmployee_OmittingIdentityFields_PreservesNamesAndCode()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        using var client = CreateIdempotentClient();
        using var response = await client.PatchAsJsonAsync(
                                 "/api/v1/employees/batch",
                                 new
                                 {
                                     Updates = new[]
                                     {
                                         new
                                         {
                                             employee.Id,
                                             IfMatch = ConcurrencyTokenHelper.ToHeader(employee.xmin),
                                             Status = employee.Status.ToString(),
                                             employee.JoinedAt,
                                             NumberOfChildren = 1
                                         }
                                     }
                                 },
                                 TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);

        using var manager = CreateClient();
        var (detail, profile) =
            await manager.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(
                new() { Id = employee.Id });
        detail.StatusCode.ShouldBe(HttpStatusCode.OK);
        profile.FirstName.ShouldBe("Original");
        profile.LastName.ShouldBe("Name");
        profile.EmployeeCode.ShouldBe("ORIGINAL-001");
        profile.NumberOfChildren.ShouldBe(1);
    }

    [Fact]
    public async Task BatchUpdateEmployee_BlankFirstNameAndOverlongLastName_ReturnValidationErrors()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        var (response, result) = await PatchIdentityAsync(employee, "   ", new('L', 257));

        response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.Successful.ShouldBeEmpty();
        var failure = result.Failed.Single();
        failure.Status.ShouldBe(400);
        failure.Errors["firstName"].ShouldContain("First name cannot be blank.");
        failure.Errors["lastName"].Single().ShouldContain("256 characters");
    }

    [Fact]
    public async Task BatchUpdateEmployee_PendingInvitationCode_RejectsCaseInsensitiveCollision()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var invitation = new Invitation
            {
                OrganizationId = DefaultOrganizationId,
                InvitedById = DefaultUserId,
                Email = $"invite-{employee.Id:N}@test.com",
                Token = $"invite-{employee.Id:N}",
                Status = InvitationStatus.Pending,
                CustomEmployeeCode = "RESERVED-001",
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            };
            await OnboardingTestData.CompleteAsync(db, invitation);
            db.Invitations.Add(invitation);
            await db.SaveChangesAsync();
        });

        var (response, result) = await PatchIdentityAsync(employee, code: "reserved-001");

        response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.Successful.ShouldBeEmpty();
        var failure = result.Failed.Single();
        failure.Status.ShouldBe(409);
        failure.Errors["EmployeeCode"].ShouldContain("Already in use.");
    }

    [Theory, InlineData("CHANGED-002"), InlineData("FIXED-001")]
    public async Task BatchUpdateEmployee_ModifyExistingCode_PersistsRequestedCasing(string requestedCode)
    {
        var e1Id = Guid.Empty;
        var t1 = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u1);

            var e1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "fixed-001",
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(e1);
            await db.SaveChangesAsync();

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            e1Id = e1.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
        });

        var req = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id,
                    IfMatch = t1,
                    EmployeeCode = requestedCode,
                    Status = EmployeeStatus.Active,
                    JoinedAt = new(2026, 1, 1),
                    DateOfBirth = new(2000, 1, 1)
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(
                req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.Failed.ShouldBeEmpty();
        res.Successful.Single().Id.ShouldBe(e1Id);

        var updated = await ExecuteDbContextAsync(db => db.Employees.AsNoTracking().SingleAsync(e => e.Id == e1Id));
        updated.EmployeeCode.ShouldBe(requestedCode);
    }

    [Fact]
    public async Task BatchUpdateEmployee_DuplicateCode_ReturnsPartialSuccess()
    {
        var e1Id = Guid.Empty;
        var t1 = string.Empty;
        var takenCode = "TAKEN-IN-USE-1";

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c1_{Guid.NewGuid():N}", Email = $"u1_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c2_{Guid.NewGuid():N}", Email = $"u2_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.AddRange(u1, u2);

            var e1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "ORIGINAL-001",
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
                EmployeeCode = takenCode,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.AddRange(e1, e2);
            await db.SaveChangesAsync();

            var freshE1 = await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == e1.Id);
            e1Id = e1.Id;
            t1 = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
        });

        var req = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = e1Id,
                    IfMatch = t1,
                    EmployeeCode = takenCode.ToLowerInvariant(),
                    Status = EmployeeStatus.Active,
                    JoinedAt = new(2026, 1, 1),
                    DateOfBirth = new(2000, 1, 1)
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(
                req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Failed.Count.ShouldBe(1);

        var fail = res.Failed[0];
        fail.Status.ShouldBe(409);
        fail.Errors["EmployeeCode"].ShouldContain("Already in use.");
    }

    [Fact]
    public async Task BatchUpdateEmployee_JoinDateHistoryConflict_DoesNotFailOtherItems()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);
        var otherId = await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceRegularizationRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc), Status = RequestStatus.Cancelled
                });
            var other = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                JoinedAt = date,
                User = new()
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid()}@test.com"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = date, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(other);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            return other.Id;
        });
        var request = new BatchUpdateEmployeeRequest
        {
            Updates =
            [
                new()
                {
                    Id = DefaultEmployeeId, IfMatch = await GetConcurrencyTokenAsync<Employee>(DefaultEmployeeId),
                    JoinedAt = date.AddDays(1), Status = EmployeeStatus.Active
                },
                new()
                {
                    Id = otherId, IfMatch = await GetConcurrencyTokenAsync<Employee>(otherId),
                    JoinedAt = date.AddDays(1), Status = EmployeeStatus.Active
                }
            ]
        };
        var (response, result) = await CreateIdempotentClient()
                                     .PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest,
                                         BatchOperationResponse>(request);
        response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        result.Failed.ShouldHaveSingleItem().Status.ShouldBe(409);
        result.Successful.ShouldHaveSingleItem().Id.ShouldBe(otherId);
    }

    private Task<Employee> CreateIdentityTestEmployeeAsync()
    {
        return ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var joinedAt = new DateOnly(2025, 1, 1);
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId, FirstName = "Original", LastName = "Name"
                },
                EmployeeCode = "ORIGINAL-001",
                Status = EmployeeStatus.Active,
                JoinedAt = joinedAt,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = joinedAt, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);
            await db.SaveChangesAsync();

            return employee;
        });
    }

    private async Task<TestResult<BatchOperationResponse>> PatchIdentityAsync(Employee employee,
                                                                              string? firstName = null,
                                                                              string? lastName = null,
                                                                              string? code = null)
    {
        using var client = CreateIdempotentClient();

        return await client.PATCHAsync<BatchUpdateEmployeeEndpoint, BatchUpdateEmployeeRequest, BatchOperationResponse>(
                   new()
                   {
                       Updates =
                       [
                           new()
                           {
                               Id = employee.Id,
                               IfMatch = ConcurrencyTokenHelper.ToHeader(employee.xmin),
                               Status = employee.Status,
                               JoinedAt = employee.JoinedAt,
                               FirstName = firstName,
                               LastName = lastName,
                               EmployeeCode = code
                           }
                       ]
                   });
    }
}