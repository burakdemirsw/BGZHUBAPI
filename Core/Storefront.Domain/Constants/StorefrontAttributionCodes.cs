using System.Collections.Generic;

namespace Storefront.Domain.Constants;

/// <summary>Sohbetten gelen satışın kuralları (dbo.StorefrontAttributedOrders).</summary>
public static class StorefrontAttributionCodes
{
    /// <summary>Ziyaretçinin sohbete son yazmasından bu kadar gün içinde verdiği sipariş sohbete sayılır (kullanıcı kararı).</summary>
    public const int WindowDays = 30;

    /// <summary>StorefrontAttributedOrders.MatchType; değerler SQL'deki CHECK kısıtıyla aynıdır.</summary>
    public static class MatchTypes
    {
        /// <summary>Kesin: sohbet eden ziyaretçinin tarayıcısı siparişi sitenin sipariş sayfasında bildirdi.</summary>
        public const string Site = "site";
        /// <summary>Kesin: siparişin telefonu ya da üyesi sohbettekiyle aynı ve siparişte sohbette konuşulan bir ürün var.</summary>
        public const string Product = "product";
        /// <summary>Olası: siparişin telefonu sohbettekiyle aynı, ama sohbette konuşulan ürün alınmadı.</summary>
        public const string Phone = "phone";
        /// <summary>Olası: siparişi veren üye son 30 günde sohbet etmişti, ama sohbette konuşulan ürün alınmadı.</summary>
        public const string Member = "member";

        /// <summary>Ciroya katılan eşleşmeler; ötekiler "olası satış" olarak ayrı gösterilir (kullanıcı kararı).</summary>
        public static readonly IReadOnlyCollection<string> Certain = [Site, Product];
    }

    /// <summary>StorefrontAttributedOrders.ExternalStatusCode ölçeği: Ticimax'in sipariş durumları (öteki platformlar buna çevrilir).</summary>
    public static class OrderStatuses
    {
        /// <summary>Ödemesi tamamlanmamış sipariş. Ticimax'in "yeni sipariş" bildirimi ödenmiş siparişte de 0 yazar.</summary>
        public const int PreOrder = 0;
        /// <summary>Onay bekliyor: ödemesi tamam, mağaza henüz onaylamadı. Ön siparişte kalan ödenmiş sipariş de böyle yazılır.</summary>
        public const int AwaitingApproval = 1;
        public const int Approved = 2;
        public const int Cancelled = 8;
        public const int Refunded = 9;
    }

    /// <summary>
    /// Ciroya sayılmayan Ticimax sipariş durumları: 0 ön sipariş (ödeme tamamlanmadı), 8 iptal, 9 iade, 10 silinmiş, 12 iade ulaştı
    /// (ödeme yapılacak), 13 iade ödemesi yapıldı, 14 teslim öncesi iptal (AI Sohbet'in satış özetiyle aynı).
    /// </summary>
    public static readonly IReadOnlyCollection<int> ExcludedTicimaxStatuses =
        [OrderStatuses.PreOrder, OrderStatuses.Cancelled, OrderStatuses.Refunded, 10, 12, 13, 14];
}
