using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// XML feed'den gelen ürün bilgilerini tutar (Google Shopping formatı).
    /// </summary>
    public class Product : BaseEntity
    {
        /// <summary>
        /// Ürün kodu (g:id).
        /// </summary>
        public string ProductCode { get; set; } = string.Empty;

        /// <summary>
        /// Ürün adı (g:title).
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Ürün açıklaması (description).
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Ana görsel URL'i (g:image_link).
        /// </summary>
        public string? ImageUrl { get; set; }

        /// <summary>
        /// Ürün sayfası URL'i (g:link).
        /// </summary>
        public string? ProductUrl { get; set; }

        /// <summary>
        /// Marka (g:brand).
        /// </summary>
        public string? Brand { get; set; }

        /// <summary>
        /// Kategori (g:google_product_category).
        /// </summary>
        public string? Category { get; set; }

        /// <summary>
        /// Normal fiyat (g:price).
        /// </summary>
        public decimal? Price { get; set; }

        /// <summary>
        /// İndirimli fiyat (g:sale_price).
        /// </summary>
        public decimal? SalePrice { get; set; }

        /// <summary>
        /// Para birimi (varsayılan TRY).
        /// </summary>
        public string? Currency { get; set; } = "TRY";

        /// <summary>
        /// Stok durumu (g:availability): in stock, out of stock.
        /// </summary>
        public string? Availability { get; set; }

        /// <summary>
        /// Ürün durumu (g:condition): new, used, refurbished.
        /// </summary>
        public string? Condition { get; set; }

        /// <summary>
        /// Varyant grup ID'si (g:item_group_id).
        /// </summary>
        public string? ItemGroupId { get; set; }

        /// <summary>
        /// Renk (additional_variant_attribute).
        /// </summary>
        public string? Color { get; set; }

        /// <summary>
        /// Beden (additional_variant_attribute).
        /// </summary>
        public string? Size { get; set; }

        /// <summary>
        /// Ek görseller JSON array olarak (g:additional_image_link).
        /// </summary>
        public string? AdditionalImages { get; set; }

        /// <summary>
        /// Delta tespiti için içerik hash'i.
        /// </summary>
        public string? ContentHash { get; set; }

        /// <summary>
        /// Son senkronizasyon tarihi.
        /// </summary>
        public DateTime? LastSyncedAt { get; set; }

        /// <summary>
        /// Ürün aktif mi?
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Barkod numarası.
        /// </summary>
        public string? Barcode { get; set; }

        /// <summary>
        /// Ürün stok kodu.
        /// </summary>
        public string? ItemCode { get; set; }

        /// <summary>
        /// Varyasyon/Entegrasyon ID'si (dış sistemdeki varyant ID).
        /// </summary>
        public int ItemIntegrationId { get; set; }

        /// <summary>
        /// Stok adedi.
        /// </summary>
        public int Stock { get; set; } = 0;

        /// <summary>
        /// Hangi şirkete ait?
        /// </summary>
        public Guid? CompanyId { get; set; }
        public virtual Company? Company { get; set; }

        /// <summary>
        /// Hangi entegrasyon kullanıcısına ait?
        /// </summary>
        public Guid? IntegrationUserId { get; set; }
        public virtual IntegrationUser? IntegrationUser { get; set; }
    }
}
