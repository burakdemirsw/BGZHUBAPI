using System.Collections.Generic;
using System.Linq;
using Wms.Domain.Enums;

namespace Wms.Application.DTOs.Common
{
    /// <summary>
    /// Bir tanımın bir dildeki adı: XxxDesc tablosunun satırı (Nebim cdXxxDesc). Dil kodu dbo.WmsDataLanguage'dadır (TR, EN ...);
    /// zorunlu dil (TR) her tanımda doludur.
    /// </summary>
    public record WmsDescriptionItem(string LangCode, string Description);

    /// <summary>Ad listesinden tek ad seçer.</summary>
    public static class WmsDescriptionNames
    {
        /// <summary>Listede / seçimde gösterilen ad: TR, yoksa ilk dil.</summary>
        public static string? Default(IReadOnlyList<WmsDescriptionItem>? items) => Pick(items, WmsDefaults.LangCode);

        /// <summary>İstenen dildeki ad; o dilde ad yoksa TR, o da yoksa ilk dil.</summary>
        public static string? Pick(IReadOnlyList<WmsDescriptionItem>? items, string langCode)
        {
            if (items is null || items.Count == 0)
                return null;
            return (items.FirstOrDefault(i => string.Equals(i.LangCode, langCode, System.StringComparison.OrdinalIgnoreCase))
                    ?? items.FirstOrDefault(i => string.Equals(i.LangCode, WmsDefaults.LangCode, System.StringComparison.OrdinalIgnoreCase))
                    ?? items[0]).Description;
        }
    }
}
