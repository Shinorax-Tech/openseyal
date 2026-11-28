using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities.Announcements;

public class Announcement : BaseEntity, ICanSoftDelete
{
    public Guid AuthorEmployeeId { get; set; }
    public Employee AuthorEmployee { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public AnnouncementPriority Priority { get; set; } = AnnouncementPriority.Normal;
    public AnnouncementStatus Status { get; set; }
    public DateTime? PinnedUntil { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? ScheduledFor { get; set; }
    public AnnouncementPublicationFailure? PublicationFailure { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool RequiresAcknowledgment { get; set; }
    public bool TargetAllEmployees { get; set; }
    public ICollection<AnnouncementAudienceGroup> AudienceGroups { get; set; } = [];
    public ICollection<AnnouncementBranchTarget> BranchTargets { get; set; } = [];
    public ICollection<AnnouncementDepartmentTarget> DepartmentTargets { get; set; } = [];
    public ICollection<AnnouncementDesignationTarget> DesignationTargets { get; set; } = [];
    public ICollection<AnnouncementReceipt> Receipts { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class AnnouncementBranchTarget : BaseEntity
{
    public Guid AudienceGroupId { get; set; }
    public AnnouncementAudienceGroup AudienceGroup { get; set; } = null!;
    public Guid AnnouncementId { get; set; }
    public Announcement Announcement { get; set; } = null!;
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public Guid OrganizationId { get; set; }
}

public class AnnouncementDepartmentTarget : BaseEntity
{
    public Guid AudienceGroupId { get; set; }
    public AnnouncementAudienceGroup AudienceGroup { get; set; } = null!;
    public Guid AnnouncementId { get; set; }
    public Announcement Announcement { get; set; } = null!;
    public Guid DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public Guid OrganizationId { get; set; }
}

public class AnnouncementDesignationTarget : BaseEntity
{
    public Guid AudienceGroupId { get; set; }
    public AnnouncementAudienceGroup AudienceGroup { get; set; } = null!;
    public Guid AnnouncementId { get; set; }
    public Announcement Announcement { get; set; } = null!;
    public Guid DesignationId { get; set; }
    public Designation Designation { get; set; } = null!;
    public Guid OrganizationId { get; set; }
}

public class AnnouncementReceipt : BaseEntity
{
    public Guid AnnouncementId { get; set; }
    public Announcement Announcement { get; set; } = null!;
    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateTime? ReadAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public Guid OrganizationId { get; set; }
}

public class AnnouncementAudienceGroup : BaseEntity
{
    public Guid AnnouncementId { get; set; }
    public Announcement Announcement { get; set; } = null!;
    public int Position { get; set; }
    public bool TargetSubordinatesOnly { get; set; }
    public ICollection<AnnouncementBranchTarget> BranchTargets { get; set; } = [];
    public ICollection<AnnouncementDepartmentTarget> DepartmentTargets { get; set; } = [];
    public ICollection<AnnouncementDesignationTarget> DesignationTargets { get; set; } = [];
    public Guid OrganizationId { get; set; }
}