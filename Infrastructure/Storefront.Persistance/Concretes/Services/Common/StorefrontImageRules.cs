using System;

namespace Storefront.Persistance.Concretes.Services.Common;

/// <summary>Ürün görseli taramasının ve aramasının ortak kuralları.</summary>
internal static class StorefrontImageRules
{
    /// <summary>Okunamayan görsel bu kadar denemeden sonra bırakılır (ürünün görsel adresi değişirse yeniden taranır).</summary>
    public const int MaxAttempts = 6;

    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromMinutes(30);

    /// <summary>Sonraki deneme: 30 dk, 1 sa, 2 sa, 4 sa… sonra.</summary>
    public static DateTime NextAttempt(int attemptCount, DateTime now)
        => now + FirstRetryDelay * Math.Pow(2, Math.Clamp(attemptCount - 1, 0, MaxAttempts));

    /// <summary>
    /// Eklentinin vektör koleksiyonu. Model adı da koleksiyonun adındadır: farklı modellerin vektörleri karşılaştırılamaz.
    /// </summary>
    public static string CollectionName(Guid companyExtensionId, string modelVersion)
        => $"storefront_{companyExtensionId:N}_{modelVersion}";
}
