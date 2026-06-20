using System.Text.Json.Serialization;

namespace QuyTrinhAI.Core.DTOs;

public record ToolPropertySchema(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("description")] string? Description = null);

public record ToolParametersSchema(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("properties")] Dictionary<string, ToolPropertySchema> Properties,
    [property: JsonPropertyName("required")] List<string> Required);

public record ToolFunctionSchema(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("parameters")] ToolParametersSchema Parameters);

public record ToolDefinition(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("function")] ToolFunctionSchema Function)
{
    public static ToolDefinition Create(
        string name,
        string description,
        Dictionary<string, ToolPropertySchema> properties,
        List<string> required)
        => new("function", new ToolFunctionSchema(name, description,
            new ToolParametersSchema("object", properties, required)));
}
