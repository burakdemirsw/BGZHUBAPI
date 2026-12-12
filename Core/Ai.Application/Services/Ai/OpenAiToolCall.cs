using System.Collections.Generic;

namespace Ai.Application.Services;

public class OpenAiToolCall
{
    public string? Id { get; set; }
    public string? Type { get; set; }
    public OpenAiFunctionCall? Function { get; set; }

    /// <summary>Çağrının sağlayıcıdaki kayıt kimliği; yanıtta düşünme kaydı varsa dolu.</summary>
    public string? ItemId { get; set; }

    /// <summary>Modelin bu çağrıdan hemen önceki düşünme kayıtları; çağrıyla birlikte modele geri verilir.</summary>
    public List<OpenAiInputItem>? Reasoning { get; set; }
}
