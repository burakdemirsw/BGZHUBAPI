#nullable enable

namespace Ai.Application.Services;

/// <summary>Model cevabını üretirken olanlar (<see cref="AiCallOptions.OnProgress"/>).</summary>
public abstract record AiModelProgress
{
    private AiModelProgress() { }

    /// <summary>Araç çağırmadan ya da internette aramadan önce yazdığı ara cümle.</summary>
    public sealed record Note(string Text) : AiModelProgress;

    /// <summary>Sağlayıcının internet araması ya da sayfa açması başladı.</summary>
    /// <param name="Text">Aranan metin ya da açılan adres; henüz bilinmiyorsa null.</param>
    public sealed record WebStarted(string Id, bool IsPage, string? Text) : AiModelProgress;

    /// <param name="ResultCount">Aramada bulunan sayfa sayısı; bilinmiyorsa null.</param>
    /// <param name="Text">Aranan metin ya da açılan sayfanın adı; bilinmiyorsa null.</param>
    public sealed record WebFinished(string Id, bool IsSuccess, int? ResultCount = null, string? Text = null) : AiModelProgress;
}
