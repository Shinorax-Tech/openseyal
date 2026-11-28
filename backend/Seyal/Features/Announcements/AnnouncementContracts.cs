using System.Linq.Expressions;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;

namespace Seyal.Features.Announcements;

public sealed class AnnouncementsGroup : Group
{
    public AnnouncementsGroup()
    {
        Configure("announcements", ep => ep.Description(x => x.WithTags("Announcements")));
    }
}

public class AnnouncementAudienceGroupInput
{
    public bool TargetSubordinatesOnly { get; set; }
    public Guid[] BranchIds { get; set; } = [];
    public Guid[] DepartmentIds { get; set; } = [];
    public Guid[] DesignationIds { get; set; } = [];
}

public class AnnouncementAudienceInput
{
    public bool TargetAllEmployees { get; set; }
    public AnnouncementAudienceGroupInput[] AudienceGroups { get; set; } = [];
}

public class AnnouncementAudiencePreviewInput : AnnouncementAudienceInput
{
    public Guid? AnnouncementId { get; set; }
}

public sealed record AnnouncementAudienceGroupResponse(bool TargetSubordinatesOnly,
                                                       AnnouncementTargetResponse[] BranchTargets,
                                                       AnnouncementTargetResponse[] DepartmentTargets,
                                                       AnnouncementTargetResponse[] DesignationTargets);

public class AnnouncementInput : AnnouncementAudienceInput
{
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public AnnouncementPriority Priority { get; set; } = AnnouncementPriority.Normal;
    public bool RequiresAcknowledgment { get; set; }
    public DateTime? PinnedUntil { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? ScheduledFor { get; set; }
}

public class AnnouncementIdRequest
{
    public Guid Id { get; set; }
}

public class AnnouncementActionRequest : AnnouncementIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class AnnouncementQuery : GridifyQuery { }

public sealed class AnnouncementFeedQuery : AnnouncementQuery
{
    public string? Before { get; set; }
}

public sealed record
    AnnouncementFeedResponse(int Count, AnnouncementResponse[] Data, bool HasMore, string? OlderCursor);

public sealed record AnnouncementTargetResponse(Guid Id,
                                                string? Name,
                                                string? BranchName = null,
                                                string? DepartmentName = null);

public sealed record AnnouncementCapabilities(bool CanEdit,
                                              bool CanPublish,
                                              bool CanCancelSchedule,
                                              bool CanArchive,
                                              bool CanDelete,
                                              bool CanViewStatistics,
                                              bool CanMarkRead = false,
                                              bool CanAcknowledge = false);

[ApiResource("Announcements", Operations = ApiOps.Crud)]
public class AnnouncementResponse
{
    public Guid Id { get; set; }
    public Guid AuthorEmployeeId { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string AuthorName { get; set; } = string.Empty;

    [ApiField(Filterable = false, Sortable = false)]
    public string? AuthorProfileImageUrl { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public Guid? AuthorBranchId { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string? AuthorBranchName { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public Guid? AuthorDepartmentId { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string? AuthorDepartmentName { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public Guid? AuthorDesignationId { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string? AuthorDesignationName { get; set; }

    public string Title { get; set; } = string.Empty;

    [ApiField(Filterable = false, Sortable = false)]
    public string Content { get; set; } = string.Empty;

    public AnnouncementPriority Priority { get; set; }
    public AnnouncementStatus Status { get; set; }
    public bool RequiresAcknowledgment { get; set; }
    public bool TargetAllEmployees { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public AnnouncementAudienceGroupResponse[] AudienceGroups { get; set; } = [];

    public DateTime? PublishedAt { get; set; }
    public DateTime? ScheduledFor { get; set; }
    public AnnouncementPublicationFailure? PublicationFailure { get; set; }
    public DateTime? PinnedUntil { get; set; }
    public bool IsPinned { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public DateTime? ReadAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public bool IsRead { get; set; }
    public bool IsAcknowledged { get; set; }

    [ApiField(Ignore = true)]
    public string? ReceiptConcurrencyToken { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public AnnouncementCapabilities Capabilities { get; set; } = new(false, false, false, false, false, false);

    public static Expression<Func<Announcement, AnnouncementResponse>> Projection(Guid employeeId, DateTime now)
        => a => new()
        {
            Id = a.Id, AuthorEmployeeId = a.AuthorEmployeeId,
            Title = a.Title, Content = a.Content, Priority = a.Priority, Status = a.Status,
            RequiresAcknowledgment = a.RequiresAcknowledgment, TargetAllEmployees = a.TargetAllEmployees,
            AudienceGroups = a.AudienceGroups.OrderBy(g => g.Position).Select(g
                => new AnnouncementAudienceGroupResponse(
                    g.TargetSubordinatesOnly,
                    g.BranchTargets.Select(t => new AnnouncementTargetResponse(t.BranchId, null)).ToArray(),
                    g.DepartmentTargets.Select(t => new AnnouncementTargetResponse(t.DepartmentId, null))
                     .ToArray(),
                    g.DesignationTargets.Select(t => new AnnouncementTargetResponse(t.DesignationId, null))
                     .ToArray())).ToArray(),
            PublishedAt = a.PublishedAt, ScheduledFor = a.ScheduledFor, PublicationFailure = a.PublicationFailure,
            PinnedUntil = a.PinnedUntil, IsPinned = a.PinnedUntil > now, ExpiresAt = a.ExpiresAt,
            CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt, DeletedAt = a.DeletedAt,
            ConcurrencyToken = a.xmin.ToString(),
            ReadAt = a.Receipts.Where(r => r.EmployeeId == employeeId).Select(r => r.ReadAt).FirstOrDefault(),
            AcknowledgedAt = a.Receipts.Where(r => r.EmployeeId == employeeId).Select(r => r.AcknowledgedAt)
                              .FirstOrDefault(),
            IsRead = a.Receipts.Any(r => r.EmployeeId == employeeId && r.ReadAt != null),
            IsAcknowledged = a.Receipts.Any(r => r.EmployeeId == employeeId && r.AcknowledgedAt != null),
            ReceiptConcurrencyToken = a.Receipts.Where(r => r.EmployeeId == employeeId).Select(r => r.xmin.ToString())
                                       .FirstOrDefault()
        };
}

public sealed record AnnouncementReceiptResponse(Guid AnnouncementId,
                                                 DateTime? ReadAt,
                                                 DateTime? AcknowledgedAt,
                                                 string ConcurrencyToken);

public sealed record AnnouncementStatsResponse(int TotalTargeted,
                                               int ReadCount,
                                               int AcknowledgedCount,
                                               int PendingReadCount,
                                               int PendingAcknowledgmentCount,
                                               decimal ReadPercentage,
                                               decimal AcknowledgedPercentage,
                                               bool RequiresAcknowledgment);

public sealed record AnnouncementAudienceOptionsResponse(bool CanCreate,
                                                         bool CanTargetAllEmployees,
                                                         bool CanTargetSubordinates,
                                                         string ContentFormat,
                                                         int TitleMaxLength,
                                                         int ContentMaxLength,
                                                         int MaxTargetsPerDimension,
                                                         int MaxAudienceGroups,
                                                         bool CanTargetTeamOnly);

public sealed record AnnouncementAudienceGroupCount(int GroupIndex, int RecipientCount);

public sealed record AnnouncementAudiencePreviewResponse(int RecipientCount, AnnouncementAudienceGroupCount[] Groups);

[ApiResource("AnnouncementAudienceRecipients", Operations = ApiOps.Read)]
public sealed class AnnouncementAudienceRecipientResponse
{
    public Guid EmployeeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string? BranchName { get; set; }
    public string? DepartmentName { get; set; }
    public string? DesignationName { get; set; }
}

[ApiResource("AnnouncementRecipients", Operations = ApiOps.Read)]
public class AnnouncementRecipientResponse
{
    public Guid EmployeeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public bool IsRead { get; set; }
    public bool IsAcknowledged { get; set; }
}

public class AnnouncementAudienceChoiceResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
}