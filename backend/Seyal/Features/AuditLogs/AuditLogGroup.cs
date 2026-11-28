namespace Seyal.Features.AuditLogs;

public sealed class AuditLogGroup : Group
{
    public AuditLogGroup()
    {
        Configure("auditlogs", ep => { ep.Description(x => x.WithTags("System Audit Logs")); });
    }
}