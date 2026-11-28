using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.BackgroundJobs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.BackgroundJobs;

public class EmployeeStatusTransitionJobTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task EmployeeStatusTransitionJob_GeneratesAuditLogs()
    {
        var scopeFactory = App.Services.GetRequiredService<IServiceScopeFactory>();
        var timeProvider = App.Services.GetRequiredService<TimeProvider>();
        var logger = NullLogger<EmployeeStatusTransitionJob>.Instance;

        var job = new EmployeeStatusTransitionJob(scopeFactory, logger, timeProvider);

        var pastDate = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime.AddDays(-2));

        var empId1 = Guid.NewGuid();
        var empId2 = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            // Setup a user for employee 1
            var user1 = new User
            {
                Id = Guid.NewGuid(), ClerkId = Guid.NewGuid().ToString(), Email = "sep@test.com", FirstName = "Sep",
                LastName = "User", OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user1);

            // Employee to separate
            var emp1 = new Employee
            {
                Id = empId1,
                OrganizationId = DefaultOrganizationId,
                UserId = user1.Id,
                Status = EmployeeStatus.Active,
                JoinedAt = pastDate.AddDays(-10),
                ExitDate = pastDate, // In the past, so should be separated
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = pastDate.AddDays(-10),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp1);

            // Setup a user for employee 2
            var user2 = new User
            {
                Id = Guid.NewGuid(), ClerkId = Guid.NewGuid().ToString(), Email = "act@test.com", FirstName = "Act",
                LastName = "User", OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user2);

            // Employee to activate
            var emp2 = new Employee
            {
                Id = empId2,
                OrganizationId = DefaultOrganizationId,
                UserId = user2.Id,
                Status = EmployeeStatus.Inactive,
                JoinedAt = pastDate, // Joined in the past, should be activated
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = pastDate, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp2);

            await db.SaveChangesAsync();
        });

        // Act
        var context = new Mock<IJobExecutionContext>();
        context.Setup(c => c.MergedJobDataMap)
               .Returns(new JobDataMap { ["OrganizationId"] = DefaultOrganizationId.ToString() });
        context.Setup(c => c.CancellationToken).Returns(CancellationToken.None);
        await job.Execute(context.Object);

        // Assert
        await ExecuteDbContextAsync(async db =>
        {
            var separated = await db.Employees.FirstAsync(e => e.Id == empId1);
            separated.Status.ShouldBe(EmployeeStatus.Separated);
            separated.UpdatedAt.Date.ShouldBe(timeProvider.GetUtcNow().UtcDateTime.Date);

            var activated = await db.Employees.FirstAsync(e => e.Id == empId2);
            activated.Status.ShouldBe(EmployeeStatus.Active);
            activated.UpdatedAt.Date.ShouldBe(timeProvider.GetUtcNow().UtcDateTime.Date);

            var auditLogs = await db.AuditLogs
                                    .Where(a => a.EntityId == empId1.ToString() || a.EntityId == empId2.ToString())
                                    .ToListAsync();
            auditLogs.Count.ShouldBeGreaterThanOrEqualTo(2);
            auditLogs.Any(a => a.EntityId == empId1.ToString() && a.Changes.Contains("Separated")).ShouldBeTrue();
            auditLogs.Any(a => a.EntityId == empId2.ToString() && a.Changes.Contains("Active")).ShouldBeTrue();
        });
    }
}