namespace Ai.Application.Services;

public class OpenAiToolCall
{
    public string? Id { get; set; }
    public string? Type { get; set; }
    public OpenAiFunctionCall? Function { get; set; }
}
