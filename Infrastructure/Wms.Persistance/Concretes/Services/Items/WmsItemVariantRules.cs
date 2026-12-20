using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services.Items
{
    /// <summary>
    /// Ürünün varyant tipi (Nebim ItemDimTypeCode, dbo.WmsItemDimType): 0 Varyantsız (tek varyant, renk ve beden boş), 1 Renk (renk
    /// zorunlu, beden boş), 2 Renk ve Beden (ikisi de zorunlu). Tipi boş ürün (siteden aktarılan eski kayıt) her birleşimi kabul eder.
    /// </summary>
    internal static class WmsItemVariantRules
    {
        public const byte NoVariant = 0;
        public const byte ColorOnly = 1;
        public const byte ColorAndSize = 2;

        public static bool Fits(byte? dimType, string? colorCode, string? itemDim1Code) => dimType switch
        {
            NoVariant => colorCode is null && itemDim1Code is null,
            ColorOnly => colorCode is not null && itemDim1Code is null,
            ColorAndSize => colorCode is not null && itemDim1Code is not null,
            _ => true
        };

        /// <summary>Varyant tipine uymayan renk / beden seçiminde nedenini söyleyen hata.</summary>
        public static void Ensure(byte? dimType, string? colorCode, string? itemDim1Code)
        {
            switch (dimType)
            {
                case NoVariant when colorCode is not null || itemDim1Code is not null:
                    throw WmsErrors.ItemVariantNotAllowed;
                case ColorOnly when colorCode is null:
                case ColorAndSize when colorCode is null:
                    throw WmsErrors.ItemVariantColorRequired;
                case ColorOnly when itemDim1Code is not null:
                    throw WmsErrors.ItemVariantSizeNotAllowed;
                case ColorAndSize when itemDim1Code is null:
                    throw WmsErrors.ItemVariantSizeRequired;
            }
        }
    }
}
