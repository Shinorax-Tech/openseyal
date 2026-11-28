using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

public class UpdateEmployeeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateEmployee_ValidRequest_Succeeds()
    {
        var deptId = Guid.Empty;
        var shiftId = Guid.Empty;
        var empId = Guid.Empty;
        var ifMatch = string.Empty;
        var userId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var dept = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = $"Dept_{Guid.NewGuid():N}"
            };
            db.Departments.Add(dept);

            var shift = new Shift { OrganizationId = DefaultOrganizationId, Name = $"Shift_{Guid.NewGuid():N}" };
            db.Shifts.Add(shift);

            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                        DepartmentId = dept.Id, ShiftId = shift.Id
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            deptId = dept.Id;
            shiftId = shift.Id;
            empId = emp.Id;
        });

        var req = new UpdateEmployeeRequest
        {
            Id = empId,
            Status = EmployeeStatus.Inactive,
            JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-30)),
            IsSpeciallyAbled = true,
            NumberOfChildren = 2
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK, await rsp.Content.ReadAsStringAsync());
        res.Id.ShouldBe(req.Id);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        res.Email.ShouldBe($"u_{userId:N}@test.com");
        res.DepartmentName.ShouldNotBeNullOrWhiteSpace();
        res.ShiftName.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();

        var updatedEmp =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.DepartmentId.ShouldBe(deptId);
        updatedEmp.ShiftId.ShouldBe(shiftId);
        updatedEmp.Status.ShouldBe(EmployeeStatus.Inactive);
        updatedEmp.JoinedAt.ShouldBe(req.JoinedAt!.Value);
        updatedEmp.DateOfBirth.ShouldBe(req.DateOfBirth!.Value);
        updatedEmp.IsSpeciallyAbled.ShouldBeTrue();
        updatedEmp.NumberOfChildren.ShouldBe(2);
    }

    [Fact]
    public async Task UpdateSupervisors_CircularDependency_ReturnsConflict()
    {
        var e1Id = Guid.Empty;
        var e3Id = Guid.Empty;
        var ifMatch = string.Empty;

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
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshE1.xmin);
            e1Id = e1.Id;
            e3Id = e3.Id;
        });

        // Attempting to set E1's supervisor to E3 should trigger a cycle
        var req = new UpdateSupervisorsRequest
        {
            Id = e1Id,
            Supervisors = [new(e3Id, SupervisorType.Primary)]
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PATCHAsync<UpdateSupervisorsEndpoint, UpdateSupervisorsRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Circular reporting hierarchy detected.");
    }

    [Fact]
    public async Task UpdateEmployee_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        var empId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = userId,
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
            db.Employees.Add(emp);
            await db.SaveChangesAsync();
            empId = emp.Id;
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var req = new UpdateEmployeeRequest
        {
            Id = empId,
            Status = EmployeeStatus.Inactive,
            JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task TransferEmployee_AssignWorkWeekProfileOverride_Succeeds()
    {
        var profileId = Guid.Empty;
        var empId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var profile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, Name = $"OverrideWwp_{Guid.NewGuid():N}" };
            db.WorkWeekProfiles.Add(profile);

            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_override_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });

            var emp = new Employee
            {
                UserId = userId,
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
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            profileId = profile.Id;
            empId = emp.Id;
        });

        var req = new EmployeeTransferRequest
        {
            Id = empId, IfMatch = ifMatch, BranchId = DefaultBranchId, WorkWeekProfileId = profileId,
            EffectiveFrom =
                DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime)
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updated =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == empId));
        updated.WorkWeekProfileId.ShouldBe(profileId);
    }

    [Fact]
    public async Task TransferEmployee_WithOtherBranchWorkWeekProfile_ReturnsBadRequest()
    {
        var otherProfileId = Guid.Empty;
        var empId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            var otherProfile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, BranchId = otherBranch.Id, Name = "Other branch schedule" };
            db.WorkWeekProfiles.Add(otherProfile);
            await db.SaveChangesAsync();
            otherProfileId = otherProfile.Id;
        });

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = userId, ClerkId = $"c_{userId:N}", Email = $"emp_local_{userId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });

            var emp = new Employee
            {
                UserId = userId,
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
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new EmployeeTransferRequest
        {
            Id = empId, IfMatch = ifMatch, BranchId = DefaultBranchId, WorkWeekProfileId = otherProfileId,
            EffectiveFrom =
                DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime)
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Work week profile is unavailable in the target branch.");
    }

    [Fact]
    public async Task UpdateEmployee_AssignManualCodeWhenNull_Succeeds()
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = user.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = null,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new UpdateEmployeeRequest
        {
            Id = empId,
            EmployeeCode = "MANUAL-001",
            Status = EmployeeStatus.Active,
            JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.EmployeeCode.ShouldBe("MANUAL-001");

        var updatedEmp =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.EmployeeCode.ShouldBe("MANUAL-001");
    }

    [Fact]
    public async Task TransferEmployee_AssignBranchWhenCodeNull_AutoGeneratesCode()
    {
        var empId = Guid.Empty;
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "NYC Office",
                Code = "NYC",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);

            var user = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = user.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = null,
                Status = EmployeeStatus.Active
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
            branchId = branch.Id;
        });

        var req = new EmployeeTransferRequest
        {
            Id = empId, IfMatch = ifMatch, BranchId = branchId,
            EffectiveFrom =
                DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime)
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.BranchId.ShouldBe(branchId);
        res.EmployeeCode.ShouldBe("NYC-0001");

        var updatedEmp =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.BranchId.ShouldBe(branchId);
        updatedEmp.EmployeeCode.ShouldBe("NYC-0001");
    }

    [Fact]
    public async Task UpdateEmployee_NameOnlyPatch_UpdatesEmployeeAndMe_AndRejectsStaleToken()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        var originalToken = employee.xmin.ToString();
        var (response, result) = await PatchIdentityAsync<EmployeeResponse>(employee, "  New  ", "");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updatedToken = result.ConcurrencyToken;
        response.Headers.ETag?.Tag.ShouldBe(ConcurrencyTokenHelper.ToHeader(updatedToken));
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

        var (stale, _) = await PatchIdentityAsync<EmptyResponse>(employee, "Stale");
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateEmployee_OmittingIdentityFields_PreservesNamesAndCode()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        using var client = CreateIdempotentClient(employee);
        using var response = await client.PatchAsJsonAsync(
                                 $"/api/v1/employees/{employee.Id}",
                                 new { Status = employee.Status.ToString(), NumberOfChildren = 1 },
                                 TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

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
    public async Task UpdateEmployee_BlankFirstNameAndOverlongLastName_ReturnValidationErrors()
    {
        var employee = await CreateIdentityTestEmployeeAsync();
        var (response, _) = await PatchIdentityAsync<EmptyResponse>(employee, "   ", new('L', 257));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("First name cannot be blank.");
        body.ShouldContain("256 characters");
    }

    [Fact]
    public async Task UpdateEmployee_PendingInvitationCode_RejectsCaseInsensitiveCollision()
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

        var (response, _) = await PatchIdentityAsync<EmptyResponse>(employee, code: "reserved-001");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldContain("Employee code is already assigned or reserved.");
    }

    [Theory, InlineData("CHANGED-002"), InlineData("FIXED-001")]
    public async Task UpdateEmployee_ModifyExistingCode_PersistsRequestedCasing(string requestedCode)
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = user.Id,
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
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new UpdateEmployeeRequest
        {
            Id = empId,
            EmployeeCode = requestedCode,
            Status = EmployeeStatus.Active,
            JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK, await rsp.Content.ReadAsStringAsync());
        res.EmployeeCode.ShouldBe(requestedCode);

        var updated = await ExecuteDbContextAsync(db => db.Employees.AsNoTracking().SingleAsync(e => e.Id == empId));
        updated.EmployeeCode.ShouldBe(requestedCode);
    }

    [Fact]
    public async Task UpdateEmployee_DuplicateCode_ReturnsConflict()
    {
        var emp1Id = Guid.Empty;
        var ifMatch1 = string.Empty;
        var takenCode = "TAKEN-CODE-99";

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

            var emp1 = new Employee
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
            var emp2 = new Employee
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
            db.Employees.AddRange(emp1, emp2);
            await db.SaveChangesAsync();

            var freshEmp1 =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp1.Id);
            ifMatch1 = ConcurrencyTokenHelper.ToHeader(freshEmp1.xmin);
            emp1Id = emp1.Id;
        });

        var req = new UpdateEmployeeRequest
        {
            Id = emp1Id,
            EmployeeCode = takenCode,
            Status = EmployeeStatus.Active,
            JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
        };

        var client = CreateIdempotentClient(ifMatch1);

        var (rsp, _) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Employee code is already assigned or reserved.");
    }

    [Fact]
    public async Task UpdateEmployee_CaseInsensitiveCodeCollision_ReturnsConflict()
    {
        var emp1Id = Guid.Empty;
        var ifMatch1 = string.Empty;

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

            var emp1 = new Employee
            {
                UserId = u1.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = null,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            var emp2 = new Employee
            {
                UserId = u2.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "EMP-UPPER-01",
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.AddRange(emp1, emp2);
            await db.SaveChangesAsync();

            var freshEmp1 =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp1.Id);
            ifMatch1 = ConcurrencyTokenHelper.ToHeader(freshEmp1.xmin);
            emp1Id = emp1.Id;
        });

        var req = new UpdateEmployeeRequest
        {
            Id = emp1Id,
            EmployeeCode = "emp-upper-01", // Lowercase variation of existing uppercase code
            Status = EmployeeStatus.Active,
            JoinedAt = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1)),
            DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-25))
        };

        var client = CreateIdempotentClient(ifMatch1);

        var (rsp, _) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Employee code is already assigned or reserved.");
    }

    [Fact]
    public async Task UpdateEmployee_ExistingBranchWithNullCode_AutoGeneratesOnUpdate()
    {
        var empId = Guid.Empty;
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Existing Branch",
                Code = "EXB",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);

            var user = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            // Employee already has BranchId, but EmployeeCode is null
            var emp = new Employee
            {
                UserId = user.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = null,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = branch.Id
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
            branchId = branch.Id;
        });

        // Update employee with their existing BranchId while EmployeeCode is currently null
        var req = new UpdateEmployeeRequest
        {
            Id = empId,
            EmployeeCode = null,
            Status = EmployeeStatus.Active,
            JoinedAt = new(2026, 1, 1),
            DateOfBirth = new(2000, 1, 1)
        };

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Employee>(empId));

        var (rsp, res) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.BranchId.ShouldBe(branchId);
        res.EmployeeCode.ShouldBe("EXB-0001");

        var updatedEmp =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.EmployeeCode.ShouldBe("EXB-0001");
    }

    [Fact]
    public async Task UpdateEmployee_ClearSupervisor_PreservesOrganization()
    {
        var empId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = $"Branch_{Guid.NewGuid():N}",
                Code = $"B{Guid.NewGuid():N}"[..6],
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, Name = $"Dept_{Guid.NewGuid():N}" };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var desig = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = dept.Id, Title = $"Desig_{Guid.NewGuid():N}" };
            var shift = new Shift { OrganizationId = DefaultOrganizationId, Name = $"Shift_{Guid.NewGuid():N}" };
            var wwp = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = $"Wwp_{Guid.NewGuid():N}" };
            db.Designations.Add(desig);
            db.Shifts.Add(shift);
            db.WorkWeekProfiles.Add(wwp);

            var supUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"csup_{Guid.NewGuid():N}", Email = $"sup_{Guid.NewGuid():N}@test.com",
                FirstName = "Super", LastName = "Visor", OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(supUser);
            var supEmp = new Employee
            {
                UserId = supUser.Id,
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
            db.Employees.Add(supEmp);

            var empUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"cemp_{Guid.NewGuid():N}", Email = $"emp_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(empUser);
            var emp = new Employee
            {
                UserId = empUser.Id,
                OrganizationId = DefaultOrganizationId,
                Supervisors =
                    [new() { OrganizationId = DefaultOrganizationId, SupervisorId = supEmp.Id, Supervisor = supEmp }],
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, Department = dept,
                        Designation = desig,
                        Branch = branch, Shift = shift, WorkWeekProfile = wwp
                    }
                ]
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var freshEmp =
                await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == emp.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshEmp.xmin);
            empId = emp.Id;
        });

        var req = new UpdateEmployeeRequest
        {
            Id = empId,
            Status = EmployeeStatus.Active,
            JoinedAt = new(2026, 1, 1),
            DateOfBirth = new(2000, 1, 1)
        };

        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Employee>(empId));
        var (rsp, res) = await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.DepartmentId.ShouldNotBeNull();
        res.DepartmentName.ShouldNotBeNull();
        res.DesignationId.ShouldNotBeNull();
        res.DesignationTitle.ShouldNotBeNull();
        res.BranchId.ShouldNotBeNull();
        res.BranchName.ShouldNotBeNull();
        res.Supervisors.Count.ShouldBe(1);
        res.WorkWeekProfileId.ShouldNotBeNull();
        res.WorkWeekProfileName.ShouldNotBeNull();
        res.ShiftId.ShouldNotBeNull();
        res.ShiftName.ShouldNotBeNull();

        var updatedEmp =
            await ExecuteDbContextAsync(async db
                => await db.Employees.Include(e => e.Assignments).AsNoTracking().FirstAsync(e => e.Id == empId));
        updatedEmp.DepartmentId.ShouldNotBeNull();
        updatedEmp.DesignationId.ShouldNotBeNull();
        updatedEmp.BranchId.ShouldNotBeNull();
        updatedEmp.Supervisors.Count.ShouldBe(1);
        updatedEmp.WorkWeekProfileId.ShouldNotBeNull();
        updatedEmp.ShiftId.ShouldNotBeNull();
    }

    [Fact]
    public async Task UpdateEmployee_JoinDateAfterRegularizationHistory_ReturnsConflict()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceRegularizationRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date,
                    CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc), Status = RequestStatus.Cancelled
                });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        var token = await GetConcurrencyTokenAsync<Employee>(DefaultEmployeeId);
        var request = new UpdateEmployeeRequest
        {
            Id = DefaultEmployeeId, IfMatch = ConcurrencyTokenHelper.ToHeader(uint.Parse(token)),
            JoinedAt = date.AddDays(1), Status = EmployeeStatus.Active
        };
        var (response, _) = await CreateIdempotentClient(token)
                                .PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, EmptyResponse>(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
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

    private async Task<TestResult<TResponse>> PatchIdentityAsync<TResponse>(Employee employee,
                                                                            string? firstName = null,
                                                                            string? lastName = null,
                                                                            string? code = null) where TResponse : class
    {
        using var client = CreateIdempotentClient(employee);

        return await client.PATCHAsync<UpdateEmployeeEndpoint, UpdateEmployeeRequest, TResponse>(
                   new()
                   {
                       Id = employee.Id,
                       Status = employee.Status,
                       FirstName = firstName,
                       LastName = lastName,
                       EmployeeCode = code
                   });
    }
}