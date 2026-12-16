using System.Collections.Generic;

namespace Storefront.Domain.Constants;

/// <summary>Sohbetten gelen satışın kuralları (dbo.StorefrontAttributedOrders).</summary>
public static class StorefrontAttributionCodes
{
    /// <summary>Ziyaretçinin sohbete son yazmasından bu kadar gün içinde verdiği sipariş sohbete sayılır (kullanıcı kararı).</summary>
    public const int WindowDays = 30;

    /// <summary>StorefrontAttributedOrders.MatchType</summary>
    public static class MatchTypes
    {
        /// <summary>Sohbet eden ziyaretçinin tarayıcısı siparişi sitenin sipariş sayfasında bildirdi.</summary>
        public const string Site = "site";
        /// <summary>Siparişi veren üye son 30 günde sohbet etmişti; aynı kişi olduğu kesin değil.</summary>
        public const string Member = "member";
    }

    /// <summary>
    /// Ciroya sayılmayan Ticimax sipariş durumları: 0 ön sipariş (ödeme tamamlanmadı), 8 iptal, 9 iade, 10 silinmiş.
    /// </summary>
    public static readonly IReadOnlyCollection<int> ExcludedTicimaxStatuses = [0, 8, 9, 10];
}
