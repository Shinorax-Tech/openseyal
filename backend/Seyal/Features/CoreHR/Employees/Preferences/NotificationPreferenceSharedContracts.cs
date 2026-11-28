using FluentValidation;
using Seyal.Domain.Enums;

namespace Seyal.Features.CoreHR.Employees.Preferences;

public class ChannelPreferenceDto
{
    public bool Email { get; set; } = true;
    public bool PushApi { get; set; } = true;
    public bool Sms { get; set; } = true;
    public bool InApp { get; set; } = true;
    public bool WhatsApp { get; set; } = true;
}

public class NotificationPreferencesResponse
{
    public Guid EmployeeId { get; set; }
    public Dictionary<string, ChannelPreferenceDto> Preferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpdateEmployeePreferencesRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Dictionary<string, ChannelPreferenceDto> Preferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class UpdateEmployeePreferencesValidator : Validator<UpdateEmployeePreferencesRequest>
{
    public UpdateEmployeePreferencesValidator()
    {
        RuleFor(x => x.Preferences)
            .Must(BeValidEventTypes)
            .WithMessage("One or more event type keys are invalid.");
    }

    private static bool BeValidEventTypes(Dictionary<string, ChannelPreferenceDto> prefs)
    {
        var validTypes = Enum.GetNames<NotificationEventType>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        return prefs.Keys.All(validTypes.Contains);
    }
}