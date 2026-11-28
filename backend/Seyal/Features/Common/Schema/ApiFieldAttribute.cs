namespace Seyal.Features.Common.Schema;

[AttributeUsage(AttributeTargets.Property)]
public class ApiFieldAttribute : Attribute
{
    public bool Ignore { get; set; }
    public bool Filterable { get; set; } = true;
    public bool Sortable { get; set; } = true;

    /// <summary>
    /// Overrides the human-readable UI display label for this field.
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Forces the schema to advertise a specific UI type (e.g., "json") regardless of the C# type.
    /// </summary>
    public string? TypeOverride { get; set; }

    /// <summary>Static string constants used as authoritative options for string-valued capabilities.</summary>
    public Type? OptionsSource { get; set; }
}