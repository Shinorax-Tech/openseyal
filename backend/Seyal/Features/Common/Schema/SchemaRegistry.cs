using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace Seyal.Features.Common.Schema;

public static partial class SchemaRegistry
{
    private static readonly Lock _lock = new();

    private static readonly Dictionary<string, string> _acronyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Id"] = "ID",
        ["Pan"] = "PAN",
        ["Tan"] = "TAN",
        ["Tds"] = "TDS",
        ["Epf"] = "EPF",
        ["Eps"] = "EPS",
        ["Edli"] = "EDLI",
        ["Esi"] = "ESI",
        ["Ctc"] = "CTC",
        ["Lop"] = "LOP",
        ["Fbp"] = "FBP",
        ["Hq"] = "HQ",
        ["Pf"] = "PF",
        ["Poi"] = "POI",
        ["Lwf"] = "LWF",
        ["Url"] = "URL",
        ["Gst"] = "GST",
        ["Lta"] = "LTA",
        ["Nps"] = "NPS",
        ["Vpf"] = "VPF"
    };

    private static readonly HashSet<string> _lowercaseWords =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "In", "By", "For", "Of", "To", "And"
    ];

    public static Dictionary<string, object> AllSchemas
    {
        get
        {
            if (field != null)
                return field;

            lock (_lock)
                field ??= GenerateSchemas();

            return field;
        }
    }

    private static Dictionary<string, object> GenerateSchemas()
    {
        var schemas = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        var assembly = typeof(SchemaRegistry).Assembly;

        var dtoTypes = assembly.GetTypes()
                               .Where(t => t.GetCustomAttribute<ApiResourceAttribute>() != null)
                               .ToList();

        var allTypes = assembly.GetTypes();

        foreach (var type in dtoTypes)
        {
            var resourceAttr = type.GetCustomAttribute<ApiResourceAttribute>()!;
            var resourceName = resourceAttr.ResourceName;

            var singularName = type.Name.Replace("Response", "").Replace("Dto", "");

            // Parse the ApiOps bitmask correctly
            var ops = new List<string>();
            if (resourceAttr.Operations.HasFlag(ApiOps.Read))
                ops.Add("GET");
            if (resourceAttr.Operations.HasFlag(ApiOps.Create) || resourceAttr.Operations.HasFlag(ApiOps.BatchCreate))
                ops.Add("POST");
            if (resourceAttr.Operations.HasFlag(ApiOps.Update) || resourceAttr.Operations.HasFlag(ApiOps.BatchUpdate))
                ops.Add("PATCH");
            if (resourceAttr.Operations.HasFlag(ApiOps.Delete) || resourceAttr.Operations.HasFlag(ApiOps.BatchDelete))
                ops.Add("DELETE");

            var maxCreate = GetBatchLimit(allTypes, $"BatchCreate{singularName}Request");
            var maxUpdate = GetBatchLimit(allTypes, $"BatchUpdate{singularName}Request");
            var maxDelete = GetBatchLimit(allTypes, $"BatchDelete{singularName}Request");
            var maxApprove = GetBatchLimit(allTypes, $"BatchApprove{singularName}Request");
            var maxReject = GetBatchLimit(allTypes, $"BatchReject{singularName}Request");

            var batchConstraints = new Dictionary<string, int>();
            if (maxCreate.HasValue)
                batchConstraints["MaxCreate"] = maxCreate.Value;
            if (maxUpdate.HasValue)
                batchConstraints["MaxUpdate"] = maxUpdate.Value;
            if (maxDelete.HasValue)
                batchConstraints["MaxDelete"] = maxDelete.Value;
            if (maxApprove.HasValue)
                batchConstraints["MaxApprove"] = maxApprove.Value;
            if (maxReject.HasValue)
                batchConstraints["MaxReject"] = maxReject.Value;

            var relations = new List<string>();
            var fields = new Dictionary<string, object>();

            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var fieldAttr = prop.GetCustomAttribute<ApiFieldAttribute>();

                if (fieldAttr is { Ignore: true })
                    continue;

                // Extract or generate the human-readable label
                var displayAttr = prop.GetCustomAttribute<DisplayAttribute>();
                var label = !string.IsNullOrWhiteSpace(fieldAttr?.Label)
                                ? fieldAttr.Label
                                : displayAttr?.Name ?? FormatLabel(prop.Name);

                var underlyingType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
                var isCollection = underlyingType != typeof(string) &&
                                   typeof(IEnumerable).IsAssignableFrom(underlyingType);

                var elementType = isCollection switch
                {
                    true when underlyingType.IsGenericType => underlyingType.GetGenericArguments()[0],
                    true when underlyingType.IsArray => underlyingType.GetElementType() ?? typeof(object),
                    _ => underlyingType
                };

                var typeName = elementType.Name.ToLowerInvariant();
                object? enumOptions = null;

                if (elementType.IsEnum)
                {
                    typeName = elementType.IsDefined(typeof(FlagsAttribute), false) ? "enum-multi" : "enum";
                    enumOptions = GetEnumOptions(elementType);
                }

                var uiType = typeName switch
                {
                    "guid" => "uuid",
                    "int32" or "decimal" or "double" or "single" or "int64" => "number",
                    "datetime" or "datetimeoffset" => "datetime",
                    "dateonly" => "date",
                    "timeonly" => "time",
                    "boolean" => "boolean",
                    "string" => "string",
                    "enum" or "enum-multi" => typeName,
                    _ => "object"
                };

                // Apply the TypeOverride if provided (e.g., for JSON fields)
                if (!string.IsNullOrEmpty(fieldAttr?.TypeOverride))
                {
                    uiType = fieldAttr.TypeOverride;
                    isCollection = false; // Treat overrides like "json" as single entities
                }

                if (fieldAttr?.OptionsSource is { } optionsSource)
                {
                    enumOptions = optionsSource.GetFields(BindingFlags.Public | BindingFlags.Static)
                                               .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                                               .Select(f => new
                                               {
                                                   Value = (string)f.GetRawConstantValue()!,
                                                   Label = FormatLabel(f.Name)
                                               })
                                               .ToList();
                }

                if (prop.Name.EndsWith("Id", StringComparison.Ordinal) && prop.Name != "Id")
                {
                    var relationName = prop.Name[..^2];
                    relations.Add(char.ToLowerInvariant(relationName[0]) + relationName[1..]);
                }

                var camelCaseName = char.ToLowerInvariant(prop.Name[0]) + prop.Name[1..];

                var isIdField = prop.Name.Equals("Id", StringComparison.OrdinalIgnoreCase) ||
                                prop.Name.EndsWith("Id", StringComparison.Ordinal);

                var isFilterable = fieldAttr?.Filterable ?? !isCollection;
                var isSortable = fieldAttr?.Sortable ?? (!isCollection && !isIdField);

                if (isCollection)
                {
                    fields[camelCaseName] = new
                    {
                        Label = label,
                        Type = "array",
                        Filterable = false,
                        Sortable = false,
                        ItemSchema = new { Type = uiType, Options = enumOptions }
                    };
                }
                else
                {
                    fields[camelCaseName] = new
                    {
                        Label = label,
                        Type = uiType,
                        Filterable = isFilterable,
                        Sortable = isSortable,
                        Options = enumOptions,
                        Operations = isFilterable ? GetOperators(uiType) : null
                    };
                }
            }

            schemas[resourceName] = new
            {
                Resource = resourceName,
                Operations = ops.Distinct().ToList(),
                BatchConstraints = batchConstraints.Count > 0 ? batchConstraints : null,
                Fields = fields,
                Relations = relations.Distinct().ToList()
            };
        }

        return schemas;
    }

    private static string FormatLabel(string propName)
    {
        var raw = PascalCaseRegex().Replace(propName, "$1 $2");
        var words = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        for (var i = 0; i < words.Length; i++)
        {
            var word = words[i];
            if (_acronyms.TryGetValue(word, out var acronym))
                words[i] = acronym;
            else if (i > 0 && _lowercaseWords.Contains(word))
                words[i] = word.ToLowerInvariant();
        }

        return string.Join(" ", words);
    }

    private static int? GetBatchLimit(Type[] allTypes, string typeName)
    {
        var type = allTypes.FirstOrDefault(t => t.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase));

        return type?.GetCustomAttribute<BatchLimitsAttribute>()?.MaxItems;
    }

    private static string[] GetOperators(string uiType)
        => uiType switch
        {
            "string" => ["=*", "^", "$", "="],
            "number" or "datetime" or "date" or "time" => [">", "<", ">=", "<=", "="],
            _ => ["=", "!="] // boolean, enum, uuid, json
        };

    private static List<object> GetEnumOptions(Type enumType)
    {
        var options = new List<object>();
        var names = Enum.GetNames(enumType);

        foreach (var name in names)
        {
            var field = enumType.GetField(name);
            var displayAttr = field?.GetCustomAttribute<DisplayAttribute>();
            var label = displayAttr?.Name ?? FormatLabel(name);
            options.Add(
                new
                {
                    Value = name,
                    Label = label,
                    displayAttr?.Description
                });
        }

        return options;
    }

    [GeneratedRegex("([a-z])([A-Z])")]
    private static partial Regex PascalCaseRegex();
}