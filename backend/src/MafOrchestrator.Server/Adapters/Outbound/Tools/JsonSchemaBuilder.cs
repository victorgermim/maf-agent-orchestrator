using System.Text.Json;
using System.Text.Json.Nodes;
using MafOrchestrator.Core.Domain;
using MafOrchestrator.Core.Domain.Models;

namespace MafOrchestrator.Server.Adapters.Outbound.Tools;

public static class JsonSchemaBuilder
{
    public static JsonElement BuildFromParameters(IReadOnlyList<ToolParameterDefinition> parameters)
    {
        var properties = new JsonObject();
        var required = new JsonArray();

        foreach (var p in parameters)
        {
            var propObj = new JsonObject
            {
                ["type"] = p.Type switch
                {
                    ParameterValueType.Number => "number",
                    ParameterValueType.Integer => "integer",
                    ParameterValueType.Boolean => "boolean",
                    ParameterValueType.Array => "array",
                    ParameterValueType.Object => "object",
                    _ => "string"
                }
            };

            if (!string.IsNullOrWhiteSpace(p.Description))
            {
                propObj["description"] = p.Description;
            }

            if (p.EnumValues is { Count: > 0 })
            {
                var enumArr = new JsonArray();
                foreach (var val in p.EnumValues.Where(v => !string.IsNullOrWhiteSpace(v)))
                {
                    enumArr.Add(val);
                }

                if (enumArr.Count > 0)
                {
                    propObj["enum"] = enumArr;
                }
            }

            properties[p.Name] = propObj;

            if (p.Required)
            {
                required.Add(p.Name);
            }
        }

        var root = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = false
        };

        return JsonSerializer.SerializeToElement(root);
    }

    public static JsonElement ParseOrDefault(string? schemaJson)
    {
        if (!string.IsNullOrWhiteSpace(schemaJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(schemaJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    return doc.RootElement.Clone();
                }
            }
            catch (JsonException)
            {
                // Fall back to empty object schema
            }
        }

        return JsonDocument.Parse("""{"type":"object","properties":{}}""").RootElement.Clone();
    }
}
