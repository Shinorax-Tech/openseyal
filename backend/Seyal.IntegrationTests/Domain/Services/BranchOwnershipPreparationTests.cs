using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class BranchOwnershipPreparationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false)]
    public async Task BatchOwnership_ResolvesEachDepartmentNameOnlyOnce(bool tracked, bool archived)
    {
        await ExecuteDbContextAsync(async source =>
        {
            var department = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Engineering"
            };
            source.Departments.Add(department);
            (await source.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId))
                .DepartmentId = department.Id;
            await source.SaveChangesAsync();

            if (archived)
            {
                source.Departments.Remove(department);
                await source.SaveChangesAsync();
            }
            var capture = new SqlQueryCapture();
            var options = new DbContextOptionsBuilder<AppDbContext>(
                              (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>())
                          .AddInterceptors(capture).Options;
            await using var db = new AppDbContext(options);
            db.CurrentOrganizationId = DefaultOrganizationId;
            if (tracked)
                await db.Departments.SingleAsync(d => d.Id == department.Id);
            capture.Queries.Clear();
            var clock = App.Services.GetRequiredService<TimeProvider>();
            var records = Enumerable.Range(0, 500).Select(_ => new PayrollAdjustment
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                AttributionDate = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)
            }).ToArray();
            db.PayrollAdjustments.AddRange(records);
            await using var transaction = await db.Database.BeginTransactionAsync();

            await BranchOwnershipPreparation.PrepareAsync(db, clock, default);

            capture.Queries.Count(q => q.Contains("FROM \"Departments\""))
                   .ShouldBe(tracked ? 0 : 1);
            records.ShouldAllBe(r => r.DepartmentId == department.Id && r.DepartmentName == "Engineering");
        });
    }
}