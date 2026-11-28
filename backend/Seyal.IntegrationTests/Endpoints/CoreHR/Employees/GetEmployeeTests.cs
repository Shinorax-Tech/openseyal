using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class GetEmployeeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetEmployee_Success_ReturnsProjectedData()
    {
        var employeeId = Guid.Empty;
        var noticeDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-14));
        var lwd = DateOnly.FromDateTime(DateTime.UtcNow);
        var settlementDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var dob = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-30));
        var joined = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1));

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "Main Branch", Code = $"MB-{Guid.NewGuid():N}"[..10] };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var dept = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, Name = "Engineering" };
            var shift = new Shift { OrganizationId = DefaultOrganizationId, Name = "Night Shift" };
            db.Departments.Add(dept);
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();

            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"clerk_{userId:N}", Email = "eng@test.com", FirstName = "Alice",
                LastName = "Smith",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                EmployeeCode = "EMP-ALICE-01",
                JoinedAt = joined,
                DateOfBirth = dob,
                IsSpeciallyAbled = true,
                NumberOfChildren = 1,
                ExitDate = lwd,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = joined, DepartmentId = dept.Id,
                        BranchId = branch.Id, ShiftId = shift.Id
                    }
                ]
            };
            db.Employees.Add(employee);

            var contact = new Contact
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, UserId = userId, Phone = "555-1234",
                Email = "alice.work@test.com"
            };
            var image = new ProfileImage
            {
                EmployeeId = employee.Id, Type = ImageType.Employee, ObjectKey = "public/employees/alice-profile.jpg"
            };
            var bankDetail = new BankDetail
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BankName = "Test Bank",
                AccountNumber = "123456", BankRoutingCode = "TEST0123456", NationalTaxId = "ABCDE1234F"
            };
            db.Contacts.Add(contact);
            db.ProfileImages.Add(image);
            db.BankDetails.Add(bankDetail);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = employee.Id,
                SeparationType = SeparationType.Resignation,
                NoticeDate = noticeDate,
                LastWorkingDay = lwd,
                Reason = "Career growth",
                SettlementDone = true,
                SettlementDate = settlementDate
            };
            db.EmployeeSeparations.Add(separation);

            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var req = new GetEmployeeRequest { Id = employeeId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.FirstName.ShouldBe("Alice");
        res.LastName.ShouldBe("Smith");
        res.EmployeeCode.ShouldBe("EMP-ALICE-01");
        res.DepartmentName.ShouldBe("Engineering");
        res.BranchName.ShouldBe("Main Branch");
        res.ShiftName.ShouldBe("Night Shift");
        res.Status.ShouldBe(EmployeeStatus.Separated);
        res.ExitDate.ShouldBe(lwd);
        res.JoinedAt.ShouldBe(joined);
        res.DateOfBirth.ShouldBe(dob);
        res.IsSpeciallyAbled.ShouldBeTrue();
        res.NumberOfChildren.ShouldBe(1);

        res.Contact.ShouldNotBeNull();
        res.Contact.Phone.ShouldBe("555-1234");

        res.ProfileImageUrl.ShouldEndWith("public/employees/alice-profile.jpg");

        res.BankDetail.ShouldNotBeNull();
        res.BankDetail.BankName.ShouldBe("Test Bank");
        res.BankDetail.AccountNumber.ShouldBe("123456");

        res.SeparationDetails.ShouldNotBeNull();
        res.SeparationDetails.SeparationType.ShouldBe(SeparationType.Resignation);
        res.SeparationDetails.NoticeDate.ShouldBe(noticeDate);
        res.SeparationDetails.LastWorkingDay.ShouldBe(lwd);
        res.SeparationDetails.Reason.ShouldBe("Career growth");
        res.SeparationDetails.SettlementDone.ShouldBeTrue();
        res.SeparationDetails.SettlementDate.ShouldBe(settlementDate);
    }

    [Fact]
    public async Task GetEmployee_SelfReadWithoutPermission_Succeeds()
    {
        var userId = Guid.NewGuid();
        var employeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, ClerkId = $"clerk_{userId:N}", Email = "self@test.com", FirstName = "Self",
                LastName = "Read",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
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
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            employeeId = employee.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", employeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetEmployeeRequest { Id = employeeId };
        var (rsp, res) = await client.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmployeeResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(employeeId);
    }

    [Fact]
    public async Task GetEmployee_OtherReadWithoutPermission_ReturnsForbidden()
    {
        var targetEmployeeId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            var targetUser = new User
            {
                Id = targetUserId, ClerkId = $"clerk_{targetUserId:N}", Email = $"target_{targetUserId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(targetUser);

            var targetEmployee = new Employee
            {
                UserId = targetUserId,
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
            db.Employees.Add(targetEmployee);
            await db.SaveChangesAsync();
            targetEmployeeId = targetEmployee.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetEmployeeRequest { Id = targetEmployeeId };
        var (rsp, _) = await client.GETAsync<GetEmployeeEndpoint, GetEmployeeRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        rsp.Headers.ETag.ShouldBeNull();
    }
}