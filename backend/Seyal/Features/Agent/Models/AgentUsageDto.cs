namespace Seyal.Features.Agent.Models;

public class AgentUsageDto
{
    public int? OrganizationMonthlyLimit { get; set; }
    public int OrganizationMonthlyUsage { get; set; }

    public int? EmployeeDailyLimit { get; set; }
    public int EmployeeDailyUsage { get; set; }
}