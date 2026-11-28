using FluentValidation;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees.Preferences;

namespace Seyal.Features.CoreHR.Branches.Overrides;

public class BranchOverridesResponse
{
    public Guid BranchId { get; set; }
    public Dictionary<string, ChannelPreferenceDto> Overrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpdateBranchOverridesRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Dictionary<string, ChannelPreferenceDto> Overrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class UpdateBranchOverridesValidator : Validator<UpdateBranchOverridesRequest>
{
    public UpdateBranchOverridesValidator()
    {
        RuleFor(x => x.Overrides)
            .Must(BeValidEventTypes)
            .WithMessage("One or more event type keys are invalid.");
    }

    private static bool BeValidEventTypes(Dictionary<string, ChannelPreferenceDto> prefs)
    {
        var validTypes = Enum.GetNames<NotificationEventType>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        return prefs.Keys.All(validTypes.Contains);
    }
}