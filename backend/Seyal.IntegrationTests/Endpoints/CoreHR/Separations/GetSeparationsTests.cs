using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Separations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Separations;

public class GetSeparationsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task SeparationCapabilities_MatchDirectReportUpdate(bool manager)
    {
        EmployeeSeparation report = null!,
                           other = null!;
        await ExecuteDbContextAsync(async db =>
        {
            var people = await ScopedRecordTestData.SeedAsync(db, DefaultOrganizationId, DefaultEmployeeId);
            report = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id,
                LastWorkingDay = new(2026, 2, 18),
                Reason = "Before"
            };
            other = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Other.Id,
                LastWorkingDay = report.LastWorkingDay
            };
            await db.EmployeeSeparations.AddRangeAsync(report, other);
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => ScopedRecordTestData.Configure(
            c,
            AppPermissions.EmployeesRead,
            AppPermissions.EmployeesManage,
            manager));
        var (rsp, page) =
            await client.GETAsync<GetSeparationsEndpoint, GetSeparationsRequest, Paging<SeparationResponse>>(new());
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var editable = page.Data.Single(r => r.Id == report.Id);
        editable.CanEdit.ShouldBe(manager);
        editable.EditDenialReason.ShouldBe(manager ? null : RecordActionDenialCode.ManagementPermissionRequired);
        page.Data.Single(r => r.Id == other.Id).CanEdit.ShouldBeFalse();
        var (_, detail) =
            await client.GETAsync<GetSeparationEndpoint, GetSeparationRequest, SeparationResponse>(
                new() { Id = report.Id });
        detail.CanEdit.ShouldBe(editable.CanEdit);
        detail.EditDenialReason.ShouldBe(editable.EditDenialReason);
        var (edit, updated) =
            await client.PATCHAsync<UpdateSeparationEndpoint, UpdateSeparationRequest, SeparationResponse>(
                new()
                {
                    Id = report.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(editable.ConcurrencyToken),
                    LastWorkingDay = report.LastWorkingDay, Reason = "After"
                });
        edit.StatusCode.ShouldBe(manager ? HttpStatusCode.OK : HttpStatusCode.Forbidden);

        if (manager)
        {
            updated.CanEdit.ShouldBeTrue();
            updated.EditDenialReason.ShouldBeNull();
        }
        ScopedRecordTestData.NewKey(client);
        var (denied, _) = await client.PATCHAsync<UpdateSeparationEndpoint, UpdateSeparationRequest, EmptyResponse>(
                              new()
                              {
                                  Id = other.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(other.xmin.ToString()),
                                  LastWorkingDay = other.LastWorkingDay
                              });
        denied.StatusCode.ShouldBe(manager ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetSeparations_ReturnsPaginatedAndProjected()
    {
        var s1Id = Guid.Empty;
        var s2Id = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var u1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var u2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            await db.Users.AddRangeAsync(u1, u2);

            var e1 = new Employee
            {
                UserId = u1.Id,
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
            var e2 = new Employee
            {
                UserId = u2.Id,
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
            await db.Employees.AddRangeAsync(e1, e2);

            var s1 = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e1.Id, SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow), SettlementDone = true
            };
            var s2 = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e2.Id, SeparationType = SeparationType.Termination,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow), SettlementDone = false
            };
            await db.EmployeeSeparations.AddRangeAsync(s1, s2);
            await db.SaveChangesAsync();

            s1Id = s1.Id;
            s2Id = s2.Id;
        });

        var client = CreateClient();
        var req = new GetSeparationsRequest
        {
            Page = 1,
            PageSize = 10
        };

        var (rsp, res) =
            await client.GETAsync<GetSeparationsEndpoint, GetSeparationsRequest, Paging<SeparationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBeGreaterThanOrEqualTo(2);
        res.Data.Any(s => s.Id == s1Id).ShouldBeTrue();
        res.Data.Any(s => s.Id == s2Id).ShouldBeTrue();
    }

    [Fact]
    public async Task GetSeparations_WithFilter_ReturnsFilteredResults()
    {
        var uniqueReason = $"Pending Settlement {Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            var u = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"u_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u);

            var e = new Employee
            {
                UserId = u.Id,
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
            db.Employees.Add(e);

            var s = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e.Id, SeparationType = SeparationType.Abscondment,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow), Reason = uniqueReason, SettlementDone = false
            };
            db.EmployeeSeparations.Add(s);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var req = new GetSeparationsRequest
        {
            Filter = $"Reason={uniqueReason},SettlementDone=false"
        };

        var (rsp, res) =
            await client.GETAsync<GetSeparationsEndpoint, GetSeparationsRequest, Paging<SeparationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().Reason.ShouldBe(uniqueReason);
        res.Data.First().SettlementDone.ShouldBeFalse();
    }

    [Fact]
    public async Task GetSeparations_FilterByEmployeeCode_ReturnsMatchingRecord()
    {
        var testCode = $"SEP-{Guid.NewGuid():N}"[..12].ToUpperInvariant();

        await ExecuteDbContextAsync(async db =>
        {
            var u = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"sep_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u);

            var e = new Employee
            {
                UserId = u.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                EmployeeCode = testCode,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(e);

            var s = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = e.Id, SeparationType = SeparationType.Resignation,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow), Reason = "Career transition",
                SettlementDone = true
            };
            db.EmployeeSeparations.Add(s);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetSeparationsRequest
        {
            Filter = $"EmployeeCode={testCode}"
        };

        var (rsp, res) =
            await client.GETAsync<GetSeparationsEndpoint, GetSeparationsRequest, Paging<SeparationResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().EmployeeCode.ShouldBe(testCode);
        res.Data.First().SeparationType.ShouldBe(SeparationType.Resignation);
    }
}