using System.Text.Json;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Common.Services;

public interface IAuditLoggerService
{
    /// <summary>
    /// Explicitly logs a business action
    /// Note: You still need to call dbContext.SaveChangesAsync() after calling this.
    /// </summary>
    void LogAction<TEntity>(Guid entityId, AuditActionType actionType, string summary, object? customDetails = null)
        where TEntity : class;
}

public class AuditLoggerService(AppDbContext dbContext, ICurrentUserService currentUser) : IAuditLoggerService
{
    public void LogAction<TEntity>(Guid entityId,
                                   AuditActionType actionType,
                                   string summary,
                                   object? customDetails = null) where TEntity : class
    {
        if (currentUser.OrganizationId == null)
            return;

        var auditLog = new AuditLog
        {
            OrganizationId = currentUser.OrganizationId.Value,
            UserId = currentUser.UserId,
            EmployeeId = currentUser.EmployeeId,
            EntityType = typeof(TEntity).Name,
            EntityId = entityId.ToString(),
            ActionType = actionType,
            Summary = summary,
            Changes = customDetails != null ? JsonSerializer.Serialize(customDetails) : null
        };

        dbContext.AuditLogs.Add(auditLog);
    }
}