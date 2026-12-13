using System;

namespace Storefront.Application.Services;

/// <summary>
/// Temsilcinin sohbete şu an yazdığı bilgisi. Bellekte birkaç saniye tutulur, kaydedilmez; widget yoklarken okur.
/// </summary>
public interface IStorefrontTypingTracker
{
    void MarkOperatorTyping(Guid sessionId);

    /// <summary>Mesaj gönderildi ya da yazı silindi.</summary>
    void ClearOperatorTyping(Guid sessionId);

    bool IsOperatorTyping(Guid sessionId);
}
