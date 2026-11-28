using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class UpdateInitialEmployeeAssignmentEndpointTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static readonly DateOnly Today = new(2026, 11, 3);

    protected override async ValueTask SetupAsync()
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2026, 11, 3, 9, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        await base.SetupAsync();
    }

    private Task<UpdateInitialEmployeeAssignmentRequest> SeedAsync(DateOnly joinedAt)
        => ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(e => e.Assignments)
                                   .SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().EffectiveFrom = joinedAt;
            employee.JoinedAt = joinedAt;
            await db.SaveChangesAsync();

            return new UpdateInitialEmployeeAssignmentRequest
            {
                Id = employee.Id, JoinedAt = joinedAt, BranchId = DefaultBranchId,
                IfMatch = ConcurrencyTokenHelper.ToHeader(employee.xmin)
            };
        });

    [Theory, InlineData(1, true), InlineData(-1, false)]
    public async Task PopulatedValuesCanOnlyBeClearedBeforeOrOnJoiningWithoutHistory(int joinedOffset, bool allowed)
    {
        var req = await SeedAsync(Today.AddDays(joinedOffset));
        await ExecuteDbContextAsync(async db =>
        {
            var profile = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = "Initial schedule" };
            db.WorkWeekProfiles.Add(profile);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == req.Id);
            assignment.WorkWeekProfileId = profile.Id;
            await db.SaveChangesAsync();
        });
        var (response, _) = await CreateIdempotentClient(req.IfMatch)
                                .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                    UpdateInitialEmployeeAssignmentRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(allowed ? HttpStatusCode.OK : HttpStatusCode.Conflict);
        var profileId = await ExecuteDbContextAsync(db => db.EmployeeAssignments.AsNoTracking()
                                                            .Where(a => a.EmployeeId == req.Id)
                                                            .Select(a => a.WorkWeekProfileId).SingleAsync());
        profileId.HasValue.ShouldBe(!allowed);
    }

    [Fact]
    public async Task OnboardingRequiresTargetBranchAuthority()
    {
        var req = await SeedAsync(Today.AddDays(1));
        req.BranchId = await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Restricted", Code = "RST" };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            return branch.Id;
        });
        var client = CreateIdempotentClient(req.IfMatch);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.EmployeesManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[] { new PermissionScopeClaim(AppPermissions.EmployeesManage, false, [DefaultBranchId]) }));
        var (response, _) = await client
                                .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                    UpdateInitialEmployeeAssignmentRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OnboardingRejectsJoiningDateThatCrossesLaterTransfer()
    {
        var req = await SeedAsync(Today);
        var (created, employee) = await CreateIdempotentClient(req.IfMatch)
                                      .POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest,
                                          EmployeeResponse>(
                                          new()
                                          {
                                              Id = req.Id, BranchId = req.BranchId, EffectiveFrom = Today.AddDays(2),
                                              IfMatch = req.IfMatch
                                          });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        req.IfMatch = ConcurrencyTokenHelper.ToHeader(employee.ConcurrencyToken);
        req.JoinedAt = Today.AddDays(3);
        var (response, _) = await CreateIdempotentClient(req.IfMatch)
                                .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                    UpdateInitialEmployeeAssignmentRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var stored = await ExecuteDbContextAsync(db => db.Employees.AsNoTracking()
                                                         .SingleAsync(e => e.Id == req.Id));
        stored.JoinedAt.ShouldBe(Today);
    }

    [Fact]
    public async Task FutureInitialAssignmentCanBeReplacedAndJoiningDateCorrected()
    {
        var req = await SeedAsync(Today.AddDays(1));
        var branch = await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Destination", Code = "DST" };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            return branch.Id;
        });
        req.BranchId = branch;
        req.JoinedAt = Today;
        var (response, employee) = await CreateIdempotentClient(req.IfMatch)
                                       .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                           UpdateInitialEmployeeAssignmentRequest, EmployeeResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        employee.BranchId.ShouldBe(branch);
        employee.JoinedAt.ShouldBe(Today);
        employee.EmployeeCode.ShouldNotBeNullOrWhiteSpace();
        employee.ConcurrencyToken.ShouldNotBe(req.IfMatch);
        response.Headers.ETag.ShouldNotBeNull();
        await ExecuteDbContextAsync(async db =>
        {
            var assignments = await db.EmployeeAssignments.AsNoTracking()
                                      .Where(a => a.EmployeeId == DefaultEmployeeId).ToListAsync();
            assignments.Count.ShouldBe(1);
            assignments[0].EffectiveFrom.ShouldBe(Today);
            assignments[0].BranchId.ShouldBe(branch);
        });
    }

    [Fact]
    public async Task SameDayOnboardingCanBeCompletedWithoutCreatingTransfer()
    {
        var req = await SeedAsync(Today);
        req.DepartmentId = await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Engineering"
            };
            db.Departments.Add(department);
            await db.SaveChangesAsync();

            return department.Id;
        });
        var (response, employee) = await CreateIdempotentClient(req.IfMatch)
                                       .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                           UpdateInitialEmployeeAssignmentRequest, EmployeeResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        employee.DepartmentId.ShouldBe(req.DepartmentId);
        var (listResponse, assignments) = await CreateClient()
                                              .GETAsync<GetEmployeeAssignmentsEndpoint, GetEmployeeAssignmentsRequest,
                                                  Paging<EmployeeAssignmentResponse>>(new() { Id = DefaultEmployeeId });
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        assignments.Data.Count().ShouldBe(1);
        var initial = assignments.Data.Single();
        initial.IsInitial.ShouldBeTrue();
        initial.CanCancel.ShouldBeFalse();
        initial.EmployeeConcurrencyToken.ShouldBe(employee.ConcurrencyToken);
    }

    [Fact]
    public async Task InitialAssignmentUsesDedicatedEndpointAndCannotBeCancelled()
    {
        var req = await SeedAsync(Today.AddDays(1));
        var (response, _) = await CreateIdempotentClient(req.IfMatch)
                                .POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest, EmptyResponse>(
                                    new()
                                    {
                                        Id = req.Id, BranchId = req.BranchId, EffectiveFrom = req.JoinedAt,
                                        IfMatch = req.IfMatch
                                    });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).ShouldContain("initial-assignment");
        var id = await ExecuteDbContextAsync(db => db.EmployeeAssignments.AsNoTracking()
                                                     .Where(a => a.EmployeeId == DefaultEmployeeId).Select(a => a.Id)
                                                     .SingleAsync());
        var (cancel, _) = await CreateIdempotentClient(req.IfMatch)
                              .DELETEAsync<CancelEmployeeTransferEndpoint, CancelEmployeeTransferRequest,
                                  EmptyResponse>(new() { Id = req.Id, TransferId = id, IfMatch = req.IfMatch });
        cancel.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await cancel.Content.ReadAsStringAsync()).ShouldContain("initial-assignment");
    }

    [Fact]
    public async Task StaleEmployeeTokenIsRejected()
    {
        var req = await SeedAsync(Today);
        req.IfMatch = "\"1\"";
        var (response, _) = await CreateIdempotentClient(req.IfMatch)
                                .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                    UpdateInitialEmployeeAssignmentRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task ExistingHistoryPreventsReplacingInitialBranch()
    {
        var req = await SeedAsync(Today.AddDays(1));
        req.BranchId = await ExecuteDbContextAsync(async db =>
        {
            db.TimeSheets.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = req.JoinedAt });
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Destination", Code = "DST" };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            return branch.Id;
        });
        var (response, _) = await CreateIdempotentClient(req.IfMatch)
                                .PUTAsync<UpdateInitialEmployeeAssignmentEndpoint,
                                    UpdateInitialEmployeeAssignmentRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var assignment = await ExecuteDbContextAsync(db => db.EmployeeAssignments.AsNoTracking()
                                                             .SingleAsync(a => a.EmployeeId == DefaultEmployeeId));
        assignment.BranchId.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task LaterFutureTransferRemainsCancellable()
    {
        var req = await SeedAsync(Today);
        var (created, employee) = await CreateIdempotentClient(req.IfMatch)
                                      .POSTAsync<CreateEmployeeTransferEndpoint, EmployeeTransferRequest,
                                          EmployeeResponse>(
                                          new()
                                          {
                                              Id = req.Id, BranchId = req.BranchId, EffectiveFrom = Today.AddDays(1),
                                              IfMatch = req.IfMatch
                                          });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var (_, assignments) = await CreateClient()
                                   .GETAsync<GetEmployeeAssignmentsEndpoint, GetEmployeeAssignmentsRequest,
                                       Paging<EmployeeAssignmentResponse>>(new() { Id = req.Id });
        var transfer = assignments.Data.Single(a => !a.IsInitial);
        transfer.CanCancel.ShouldBeTrue();
        var (cancel, _) = await CreateIdempotentClient(employee.ConcurrencyToken)
                              .DELETEAsync<CancelEmployeeTransferEndpoint, CancelEmployeeTransferRequest,
                                  EmployeeResponse>(
                                  new()
                                  {
                                      Id = req.Id, TransferId = transfer.Id,
                                      IfMatch = ConcurrencyTokenHelper.ToHeader(employee.ConcurrencyToken)
                                  });
        cancel.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}