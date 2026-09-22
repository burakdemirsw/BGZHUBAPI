using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Ai.Application.Services;

public class OpenAiPropertyDefinition
{
    public string Type { get; set; } = "string";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Format { get; set; }

    public string? Description { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Enum { get; set; }

    /// <summary>array type için eleman şemAsı</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OpenAiPropertyDefinition? Items { get; set; }

    /// <summary>object type için iç property'ler</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, OpenAiPropertyDefinition>? Properties { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Required { get; set; }
}
