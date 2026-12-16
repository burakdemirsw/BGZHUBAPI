#nullable enable

using System;

namespace Ai.Application.DTOs.Chat;

/// <summary>
/// Cevap hazırlanırken hafızada yapılan değişiklik; cevabın altında "Hafızaya eklendi · Geri al" olarak gösterilir ve cevapla
/// birlikte saklanır.
/// </summary>
/// <param name="Id">Hafıza kaydı; silinen kayıtta artık yoktur.</param>
/// <param name="Scope">Kaydın kapsamı (<c>AiMemoryScopes</c>).</param>
/// <param name="Action">Ne yapıldığı (<see cref="AiChatMemoryActions"/>).</param>
public sealed record AiChatMemoryNote(Guid Id, string Scope, string Title, string Action);

public static class AiChatMemoryActions
{
    /// <summary>Yeni kayıt açıldı; ekranda geri alınabilir.</summary>
    public const string Saved = "saved";

    /// <summary>Aynı başlıktaki kayıt güncellendi.</summary>
    public const string Updated = "updated";

    /// <summary>Kayıt silindi.</summary>
    public const string Forgotten = "forgotten";
}
