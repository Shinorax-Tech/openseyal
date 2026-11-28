namespace Seyal.Domain.Enums;

public enum AnnouncementStatus
{
    Draft,
    Published,
    Archived,
    Scheduled
}

public enum AnnouncementPriority
{
    Low,
    Normal,
    High,
    Urgent
}

public enum AnnouncementPublicationFailure
{
    AuthorityRevoked,
    Expired,
    InvalidAudience
}