namespace Seyal.Features.Notifications.Models;

/// <summary>
/// A standardized record to identify a notification recipient.
/// </summary>
public record TargetUser(Guid OrganizationId,
                         Guid EmployeeId,
                         Guid? BranchId,
                         string Email,
                         string FullName);