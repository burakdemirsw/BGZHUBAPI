using System;

namespace Wms.Application.DTOs.Common
{
    /// <summary>
    /// WMS listeleme uçlarının ortak sayfa sınırları. İstemci 0/negatif ya da aşırı büyük sayfa
    /// gönderdiğinde sorgunun tüm tabloyu çekmemesi için değerler tek yerde kıstırılır.
    /// </summary>
    public static class WmsPagination
    {
        /// <summary>Sayfa boyutu verilmediğinde veya geçersiz olduğunda kullanılan değer.</summary>
        public const int DefaultPageSize = 20;

        /// <summary>Tek istekte dönülebilecek en fazla kayıt sayısı.</summary>
        public const int MaxPageSize = 200;

        /// <summary>Sayfa numarasını 1'den küçük olmayacak şekilde düzeltir.</summary>
        public static int NormalizePageNumber(int pageNumber) => pageNumber < 1 ? 1 : pageNumber;

        /// <summary>Sayfa boyutunu [1, <see cref="MaxPageSize"/>] aralığına kıstırır.</summary>
        public static int NormalizePageSize(int pageSize) =>
            pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
    }
}
