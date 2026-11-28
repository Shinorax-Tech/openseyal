using System.Text.Json;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.IntegrationTests.Setup;

internal static class ScopedRecordTestData
{
    public static async Task<(Employee Report, Employee Other)> SeedAsync(AppDbContext db,
                                                                          Guid organizationId,
                                                                          Guid supervisorId)
    {
        var branch = new Branch { OrganizationId = organizationId, Name = "Scoped record branch", Code = "SCOPED" };
        db.Branches.Add(branch);

        Employee Person(string name, bool report)
        {
            var employee = new Employee
            {
                OrganizationId = organizationId,
                JoinedAt = new(2010, 1, 1),
                User = new()
                {
                    OrganizationId = organizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid():N}@test.com", FirstName = name, LastName = "Employee"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = organizationId, EffectiveFrom = new(2010, 1, 1), BranchId = branch.Id
                    }
                ]
            };
            if (report)
                employee.Supervisors.Add(new() { OrganizationId = organizationId, SupervisorId = supervisorId });
            db.Employees.Add(employee);

            return employee;
        }

        var report = Person("Direct report", true);
        var other = Person("Unrelated", false);
        await db.SaveChangesAsync();

        return (report, other);
    }

    public static void Configure(HttpClient client, string readPermission, string managePermission, bool manager)
    {
        PermissionScopeClaim[] scopes = manager
                                            ?
                                            [
                                                new(readPermission, true, []),
                                                new(managePermission, false, [], [], true)
                                            ]
                                            : [new(readPermission, true, [])];
        client.DefaultRequestHeaders.Add("X-Test-Permissions", string.Join(',', scopes.Select(s => s.Permission)));
        client.DefaultRequestHeaders.Add("X-Test-PermissionScopes", JsonSerializer.Serialize(scopes));
        NewKey(client);
    }

    public static void NewKey(HttpClient client)
    {
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
    }
}