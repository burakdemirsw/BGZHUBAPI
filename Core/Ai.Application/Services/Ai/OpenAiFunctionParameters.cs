using System.Collections.Generic;

namespace Ai.Application.Services;

public class OpenAiFunctionParameters
{
    public string Type { get; set; } = "object";
    public Dictionary<string, OpenAiPropertyDefinition>? Properties { get; set; }
    public List<string>? Required { get; set; }
}
