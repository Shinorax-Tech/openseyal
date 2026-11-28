using Seyal.Data;
using Seyal.Domain.Enums;

namespace Seyal.IntegrationTests.Endpoints.Payroll.FbpDeclarations;

internal static class FbpTestSalary
{
    internal static void Add(AppDbContext db,
                             Guid organizationId,
                             Guid employeeId,
                             DateOnly effectiveFrom,
                             decimal monthlyAmount = 10000m,
                             DateOnly? effectiveTo = null)
    {
        db.Salaries.Add(
            new()
            {
                OrganizationId = organizationId,
                EmployeeId = employeeId,
                EffectiveFrom = effectiveFrom,
                EffectiveTo = effectiveTo,
                AnnualCtc = 200000m,
                Earnings =
                [
                    new()
                    {
                        OrganizationId = organizationId,
                        CalculationType = ComponentValueType.FlatAmount,
                        Value = monthlyAmount,
                        EarningComponent = new()
                        {
                            OrganizationId = organizationId,
                            EarningType = EarningType.Custom,
                            DisplayName = $"FBP salary earning {Guid.NewGuid():N}",
                            IsFbpComponent = true
                        }
                    }
                ]
            });
    }
}