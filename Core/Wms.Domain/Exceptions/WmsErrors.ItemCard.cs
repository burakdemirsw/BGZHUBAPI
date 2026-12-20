using System.Net;
using Domain.Exceptions;

namespace Wms.Domain.Exceptions
{
    /// <summary>RAFTAKİP ürün kartı (Ürün Listesi / Ürün Detayı) ve ürün tanımları (fiyat tipi, hiyerarşi, benzerlik tipi) hataları.</summary>
    public static partial class WmsErrors
    {
        // ── Kart ──
        public static AppException ItemCardCodeRequired => new("WMS_ITEMCARD_001", "Ürün kodu boş olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemCardCodeAlreadyExists(string itemCode) => new("WMS_ITEMCARD_002", $"'{itemCode}' ürün kodu zaten kullanılıyor.", (int)HttpStatusCode.Conflict);
        public static AppException ItemCardNameRequired => new("WMS_ITEMCARD_003", "Ürün adı boş olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemCardInvalidOption(string field) => new("WMS_ITEMCARD_004", $"Seçilen {field} tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemCardDimTypeLocked => new("WMS_ITEMCARD_005", "Ürünün varyantları açıldığı için varyant tipi değiştirilemez; önce varyantları silin.", (int)HttpStatusCode.Conflict);

        // ── Açıklama ──
        public static AppException ItemDescriptionRequiredLanguage => new("WMS_ITEMCARD_010", "Türkçe açıklama ürünün adıdır, silinemez.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemDescriptionTextRequired => new("WMS_ITEMCARD_011", "Açıklama boş olamaz.", (int)HttpStatusCode.BadRequest);

        // ── Varyant ──
        public static AppException ItemVariantColorRequired => new("WMS_ITEMCARD_020", "Bu ürünün varyant tipinde renk zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemVariantSizeRequired => new("WMS_ITEMCARD_021", "Bu ürünün varyant tipinde beden zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemVariantSizeNotAllowed => new("WMS_ITEMCARD_022", "Bu ürünün varyant tipinde beden seçilmez; yalnız renk girilir.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemVariantNotAllowed => new("WMS_ITEMCARD_023", "Varyantsız üründe renk ve beden seçilmez; ürünün tek varyantı vardır.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemVariantAlreadyExists => new("WMS_ITEMCARD_024", "Bu renk ve beden için varyant zaten var.", (int)HttpStatusCode.Conflict);
        public static AppException ItemVariantInUse(string reason) => new("WMS_ITEMCARD_025", $"Varyant silinemez: {reason}. Satışta kullanılmasını istemiyorsanız pasif yapın.", (int)HttpStatusCode.Conflict);
        public static AppException ItemRecordNotInItem => new("WMS_ITEMCARD_026", "Kayıt bu ürüne ait değil.", (int)HttpStatusCode.NotFound);

        // ── Barkod ──
        public static AppException ItemBarcodeRequired => new("WMS_ITEMCARD_030", "Barkod boş olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemBarcodeAlreadyExists(string barcode, string itemCode) => new("WMS_ITEMCARD_031", $"'{barcode}' barkodu '{itemCode}' ürününde kullanılıyor.", (int)HttpStatusCode.Conflict);
        public static AppException ItemBarcodeInvalidQuantity => new("WMS_ITEMCARD_032", "Barkod miktarı en az 1 olmalıdır.", (int)HttpStatusCode.BadRequest);

        // ── Not / görsel ──
        public static AppException ItemNoteRequired => new("WMS_ITEMCARD_040", "Not boş olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemImageUrlInvalid => new("WMS_ITEMCARD_041", "Fotoğraf adresi geçersiz; http(s) ile başlayan bir adres ya da yüklenen dosya olmalıdır.", (int)HttpStatusCode.BadRequest);

        // ── Fiyat ──
        public static AppException ItemPriceTypeNotFound => new("WMS_ITEMCARD_050", "Seçilen fiyat tipi tanımlı değil ya da pasif.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemPriceInvalid => new("WMS_ITEMCARD_051", "Fiyat sıfırdan küçük olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemPriceCurrencyNotFound => new("WMS_ITEMCARD_052", "Seçilen para birimi tanımlı değil.", (int)HttpStatusCode.BadRequest);

        // ── Özellik / hiyerarşi ──
        public static AppException ItemAttributeTypeRequired => new("WMS_ITEMCARD_060", "Özellik tipi seçin ya da yeni tipin adını yazın.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemAttributeValueRequired => new("WMS_ITEMCARD_061", "Özellik değeri seçin ya da yeni değerin adını yazın.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemHierarchyInvalid(string detail) => new("WMS_ITEMCARD_062", $"Hiyerarşi seçimi geçersiz: {detail}", (int)HttpStatusCode.BadRequest);

        // ── Benzer ürün ──
        public static AppException ItemSimilarSelf => new("WMS_ITEMCARD_070", "Ürün kendisine benzer ürün olarak eklenemez.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemSimilarItemNotFound(string itemCode) => new("WMS_ITEMCARD_071", $"'{itemCode}' ürünü bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ItemSimilarityTypeNotFound => new("WMS_ITEMCARD_072", "Seçilen benzerlik tipi tanımlı değil ya da pasif.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemSimilarAlreadyExists => new("WMS_ITEMCARD_073", "Bu ürün aynı tiple zaten benzer ürünlerde.", (int)HttpStatusCode.Conflict);

        // ── Yıkama talimatı ──
        public static AppException ItemTextileCareGroupRepeated => new("WMS_ITEMCARD_080", "Yıkama talimatında her gruptan tek sembol seçilir.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemTextileCareSymbolNotFound => new("WMS_ITEMCARD_081", "Seçilen yıkama talimatı sembolü tanımlı değil ya da pasif.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemTextileCareColorNotInItem => new("WMS_ITEMCARD_082", "Seçilen renk bu ürünün varyantlarında yok.", (int)HttpStatusCode.BadRequest);

        // ── Tanımlar ──
        public static AppException ItemDefinitionNameRequired => new("WMS_ITEMDEF_001", "Ad boş olamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemDefinitionCodeInvalid => new("WMS_ITEMDEF_002", "Kod yalnız harf ve rakamdan oluşur (en çok 30 karakter).", (int)HttpStatusCode.BadRequest);
        public static AppException ItemHierarchyLevelInvalid => new("WMS_ITEMDEF_003", "Hiyerarşi seviyesi 1 ile 10 arasında olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemHierarchyLevelUnnamed(int levelNumber) => new("WMS_ITEMDEF_004", $"{levelNumber}. seviyeye değer eklemeden önce seviyenin adını verin.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemHierarchyLevelGap(int levelNumber) => new("WMS_ITEMDEF_005", $"Seviyeler sırayla adlandırılır: önce {levelNumber}. seviyenin adını verin.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemHierarchyValueNotFound => new("WMS_ITEMDEF_006", "Hiyerarşi değeri bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ItemDefinitionNameExists(string name) => new("WMS_ITEMDEF_007", $"'{name}' adı bu listede zaten var.", (int)HttpStatusCode.Conflict);
    }
}
