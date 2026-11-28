using System.Linq.Expressions;
using FluentValidation;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Enums;
using Seyal.Features.Common;

namespace Seyal.Features.Notifications.Templates;

[ApiResource("NotificationTemplates")]
public class NotificationTemplateResponse
{
    public static Expression<Func<NotificationTemplate, NotificationTemplateResponse>> Projection { get; } = t => new()
    {
        DeletedAt = t.DeletedAt,
        Id = t.Id,
        BranchId = t.BranchId,
        BranchName = t.Branch != null ? t.Branch.Name : null,
        EventType = t.EventType,
        Channel = t.Channel,
        SubjectTemplate = t.SubjectTemplate,
        BodyTemplate = t.BodyTemplate,
        ConcurrencyToken = t.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public NotificationEventType EventType { get; set; }
    public NotificationChannel Channel { get; set; }
    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class CreateTemplateRequest
{
    public Guid? BranchId { get; set; }
    public NotificationEventType EventType { get; set; }
    public NotificationChannel Channel { get; set; }
    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;
}

public class UpdateTemplateRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;
}

public class CreateTemplateValidator : Validator<CreateTemplateRequest>
{
    public CreateTemplateValidator()
    {
        RuleFor(x => x.EventType).IsInEnum();
        RuleFor(x => x.Channel).IsInEnum();

        RuleFor(x => x.SubjectTemplate)
            .NotEmpty().WithMessage("Subject template is required.")
            .MaximumLength(256).WithMessage("Subject template cannot exceed 256 characters.")
            .Must(FluidTemplateValidator.IsValid).WithMessage("Subject template contains invalid syntax.");

        RuleFor(x => x.BodyTemplate)
            .NotEmpty().WithMessage("Body template is required.")
            .Must(FluidTemplateValidator.IsValid).WithMessage("Body template contains invalid syntax.");
    }
}

public class UpdateTemplateValidator : Validator<UpdateTemplateRequest>
{
    public UpdateTemplateValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.SubjectTemplate)
            .NotEmpty().WithMessage("Subject template is required.")
            .MaximumLength(256).WithMessage("Subject template cannot exceed 256 characters.")
            .Must(FluidTemplateValidator.IsValid).WithMessage("Subject template contains invalid syntax.");

        RuleFor(x => x.BodyTemplate)
            .NotEmpty().WithMessage("Body template is required.")
            .Must(FluidTemplateValidator.IsValid).WithMessage("Body template contains invalid syntax.");
    }
}