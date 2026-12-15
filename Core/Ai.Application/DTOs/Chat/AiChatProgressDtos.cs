#nullable enable

using System.Collections.Generic;

namespace Ai.Application.DTOs.Chat;

/// <summary>Cevap hazırlanırken atılan adım; ekranda canlı izlenir ve cevapla birlikte saklanır.</summary>
/// <param name="Id">Aynı adımın güncellemeleri bu kimlikle eşlenir.</param>
/// <param name="Kind">Adımın türü (<see cref="AiChatStepKinds"/>).</param>
/// <param name="Title">Adımı yapan: kaynağın ya da aracın ekrandaki adı. Ara cümlede boştur.</param>
/// <param name="Detail">Ne yapıldığı; ara cümlede cümlenin kendisi.</param>
/// <param name="Status">Adımın durumu (<see cref="AiChatStepStatuses"/>).</param>
/// <param name="Result">Kısa sonuç, ör. "24 kayıt"; yoksa null.</param>
public sealed record AiChatStep(
    string Id,
    string Kind,
    string Title,
    string? Detail,
    string Status,
    string? Result = null,
    long? DurationMs = null);

public static class AiChatStepKinds
{
    /// <summary>Modelin araçlar arasında yazdığı ara cümle.</summary>
    public const string Note = "note";

    /// <summary>Veri kaynağının (eklentinin) açılması.</summary>
    public const string Source = "source";
    public const string Tool = "tool";

    /// <summary>İnternette arama.</summary>
    public const string Search = "search";

    /// <summary>İnternet sayfasının açılması.</summary>
    public const string Page = "page";

    /// <summary>Sohbete eklenen dosyanın okunması.</summary>
    public const string File = "file";
}

public static class AiChatStepStatuses
{
    public const string Running = "running";
    public const string Done = "done";
    public const string Failed = "failed";
    public const string Stopped = "stopped";
}

/// <summary>Şu an hazırlanan cevabın durumu.</summary>
/// <param name="ElapsedMs">Cevap hazırlanmaya başlayalı geçen süre.</param>
/// <param name="CanStop">Bu kullanıcı durdurabilir; cevabı yalnız soruyu soran durdurur.</param>
public sealed record AiChatProgress(IReadOnlyList<AiChatStep> Steps, long ElapsedMs, bool CanStop);

/// <summary>Biten cevabın nasıl hazırlandığı; cevapla birlikte saklanır.</summary>
/// <param name="DurationMs">Cevabın hazırlanma süresi.</param>
/// <param name="IsStopped">Kullanıcı cevabı durdurdu.</param>
public sealed record AiChatRunSummary(List<AiChatStep> Steps, long DurationMs, bool IsStopped = false);

/// <summary>Soruyu sorana canlı gönderilen adım (SignalR <c>AiChatStep</c>).</summary>
public sealed record AiChatStepNotification(System.Guid ConversationId, AiChatStep Step)
{
    public const string EventName = "AiChatStep";
}
