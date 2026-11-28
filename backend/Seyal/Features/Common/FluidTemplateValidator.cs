using Fluid;

namespace Seyal.Features.Common;

public static class FluidTemplateValidator
{
    // Requiredness and length limits belong to each caller.
    public static bool IsValid(string? template)
        => string.IsNullOrWhiteSpace(template) || new FluidParser().TryParse(template, out _, out _);
}