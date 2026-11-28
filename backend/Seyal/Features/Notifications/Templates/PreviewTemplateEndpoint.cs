using System.Globalization;
using FluentValidation;
using Fluid;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Models;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class PreviewTemplateRequest
{
    public NotificationEventType EventType { get; set; }
    public NotificationChannel Channel { get; set; }
    public Guid? BranchId { get; set; }
    public string SubjectTemplate { get; set; } = string.Empty;
    public string BodyTemplate { get; set; } = string.Empty;
    public Dictionary<string, string> SampleData { get; set; } = new();
}

public class PreviewTemplateValidator : Validator<PreviewTemplateRequest>
{
    public PreviewTemplateValidator()
    {
        RuleFor(x => x.EventType).IsInEnum();
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.SubjectTemplate).NotEmpty().MaximumLength(256)
                                       .Must(FluidTemplateValidator.IsValid)
                                       .WithMessage("Subject template contains invalid syntax.");
        RuleFor(x => x.BodyTemplate).NotEmpty().MaximumLength(100000)
                                    .Must(FluidTemplateValidator.IsValid)
                                    .WithMessage("Body template contains invalid syntax.");
        RuleFor(x => x.SampleData).NotNull().Must(data
                                      => data is { Count: <= 50 } &&
                                         data.All(pair => pair.Value != null && pair.Value.Length <= 2000))
                                  .WithMessage("Use up to 50 sample values of at most 2,000 characters each.");
    }
}

public class PreviewTemplateEndpoint(AppDbContext db, ICurrentUserService currentUser)
    : Endpoint<PreviewTemplateRequest, TemplateRenderResult>
{
    public override void Configure()
    {
        Post("templates/preview");
        Group<NotificationGroup>();
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(PreviewTemplateRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.NotificationTemplatesManage, req.BranchId);

        if (req.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == req.BranchId.Value, ct))
        {
            AddError(r => r.BranchId, "Invalid branch selected.");
            ThrowIfAnyErrors();
        }
        var definition = TemplateCatalog.Get(req.EventType);
        var variables = definition.Variables.ToDictionary(v => v.Name, StringComparer.OrdinalIgnoreCase);
        var payload = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in req.SampleData.Keys)
        {
            if (!variables.ContainsKey(key))
                AddError(r => r.SampleData, $"Unknown sample variable: {key}.");
        }

        foreach (var variable in variables.Values)
        {
            var value = req.SampleData.GetValueOrDefault(variable.Name, variable.SampleValue);

            if (variable.Type == "number")
            {
                if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
                    AddError(r => r.SampleData, $"{variable.Name} must be a number.");
                else
                    payload[variable.Name] = number;
            }
            else
                payload[variable.Name] = value;
        }
        ThrowIfAnyErrors();

        try
        {
            var rendered = await NotificationTemplateRenderer.RenderAsync(
                               req.SubjectTemplate,
                               req.BodyTemplate,
                               req.Channel,
                               payload,
                               true,
                               ct);
            await Send.OkAsync(rendered, ct);
        }
        catch (Exception ex) when (ex is FluidException or InvalidOperationException or ArgumentException)
        {
            AddError(
                r => r.BodyTemplate,
                "This template could not be previewed. Simplify its expressions and try again.");
            ThrowIfAnyErrors();
        }
    }
}