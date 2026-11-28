using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Services.Approvals;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Approvals;

public class ApprovalChainResolverTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task Resolver_SelectsEmployeeThenDepartmentThenBranchThenOrganization()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Engineering" };
            db.Departments.Add(department);
            var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            assignment.DepartmentId = department.Id;
            var branchRule = new ApprovalConfiguration
            {
                OrganizationId = DefaultOrganizationId, RequestType = ApprovalRequestType.Leave,
                BranchId = DefaultBranchId, RequireSupervisors = false, RequireParentDesignation = false,
                AdditionalApproverEmployeeIds = [SecondApproverId]
            };
            var departmentRule = new ApprovalConfiguration
            {
                OrganizationId = DefaultOrganizationId, RequestType = ApprovalRequestType.Leave,
                DepartmentId = department.Id, RequireSupervisors = false, RequireParentDesignation = false,
                AdditionalApproverEmployeeIds = [DefaultApproverId]
            };
            var employeeRule = new ApprovalConfiguration
            {
                OrganizationId = DefaultOrganizationId, RequestType = ApprovalRequestType.Leave,
                EmployeeId = DefaultEmployeeId, RequireSupervisors = false, RequireParentDesignation = false
            };
            db.ApprovalConfigurations.AddRange(branchRule, departmentRule, employeeRule);
            await db.SaveChangesAsync();
            var resolver = new ApprovalChainResolver(db);
            (await resolver.ResolveAsync(DefaultEmployeeId, ApprovalRequestType.Leave, default)).Approvers
                .ShouldBeEmpty();
            db.ApprovalConfigurations.Remove(employeeRule);
            await db.SaveChangesAsync();
            (await resolver.ResolveAsync(DefaultEmployeeId, ApprovalRequestType.Leave, default)).Approvers
                .Select(a => a.EmployeeId).ShouldBe([DefaultApproverId]);
            db.ApprovalConfigurations.Remove(departmentRule);
            await db.SaveChangesAsync();
            (await resolver.ResolveAsync(DefaultEmployeeId, ApprovalRequestType.Leave, default)).Approvers
                .Select(a => a.EmployeeId).ShouldBe([SecondApproverId]);
            db.ApprovalConfigurations.Remove(branchRule);
            await db.SaveChangesAsync();
            (await resolver.ResolveAsync(DefaultEmployeeId, ApprovalRequestType.Leave, default)).Approvers
                .Select(a => a.EmployeeId).Order().ShouldBe(new[] { DefaultApproverId, SecondApproverId }.Order());
        });
    }

    [Fact]
    public async Task MultiplePrimarySupervisors_AreDeduplicatedWithExplicitReasons()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var rule = await db.ApprovalConfigurations.SingleAsync(c => c.RequestType == ApprovalRequestType.Leave);
            rule.RequireSupervisors = true;
            db.EmployeeSupervisors.AddRange(
                new EmployeeSupervisor
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    SupervisorId = DefaultApproverId
                },
                new EmployeeSupervisor
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    SupervisorId = SecondApproverId
                });
            await db.SaveChangesAsync();
        });
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        await ExecuteDbContextAsync(async db =>
        {
            var steps = await db.RequestApprovalSteps.AsNoTracking().Where(s => s.Round.TargetRequestId == request.Id)
                                .ToListAsync();
            steps.Count.ShouldBe(2);
            steps.All(s => s.ApproverTitle.Contains("Direct Supervisor") &&
                           s.ApproverTitle.Contains("Explicit Approver")).ShouldBeTrue();
        });
    }

    [Theory, InlineData(0), InlineData(1), InlineData(3)]
    public async Task Resolver_SkipsVacanciesAndStopsAtNearestOccupiedAncestor(int vacancies)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var department = new Department
            {
                OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Engineering"
            };
            db.Departments.Add(department);
            var root = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = "Director"
            };
            var manager = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = "Manager",
                ParentDesignationId = root.Id
            };
            db.Designations.AddRange(root, manager);
            var parent = manager;

            for (var i = 0; i < vacancies; i++)
            {
                var vacant = new Designation
                {
                    OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = $"Vacancy {i}",
                    ParentDesignationId = parent.Id
                };
                db.Designations.Add(vacant);
                parent = vacant;
            }
            var staff = new Designation
            {
                OrganizationId = DefaultOrganizationId, DepartmentId = department.Id, Title = "Engineer",
                ParentDesignationId = parent.Id
            };
            db.Designations.Add(staff);

            foreach (var (employeeId, designationId) in new[]
                     {
                         (DefaultEmployeeId, staff.Id), (DefaultApproverId, manager.Id), (SecondApproverId, root.Id)
                     })
            {
                var assignment = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == employeeId);
                assignment.DepartmentId = department.Id;
                assignment.DesignationId = designationId;
            }
            var rule = await db.ApprovalConfigurations.SingleAsync(c => c.RequestType == ApprovalRequestType.Leave);
            rule.RequireSupervisors = false;
            rule.RequireParentDesignation = true;
            rule.AdditionalApproverEmployeeIds = [];
            await db.SaveChangesAsync();

            var chain = await new ApprovalChainResolver(db).ResolveAsync(
                            DefaultEmployeeId,
                            ApprovalRequestType.Leave,
                            default);
            chain.Approvers.Select(a => a.EmployeeId).ShouldBe([DefaultApproverId]);
            chain.Approvers.Single().Source.ShouldBe(ApprovalStepSource.ParentDesignation);
            chain.Approvers.Single().InclusionReasons.ShouldBe("Parent Designation (Manager)");
        });
    }
}