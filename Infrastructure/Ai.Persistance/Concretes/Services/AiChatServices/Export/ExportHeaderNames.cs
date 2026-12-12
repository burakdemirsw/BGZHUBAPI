using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <summary>Genel düzende alan adının Excel başlığı; sözlükte olmayan ad kelimelerine ayrılarak yazılır.</summary>
internal static partial class ExportHeaderNames
{
    private static readonly Dictionary<string, string> Headers = new(StringComparer.OrdinalIgnoreCase)
    {
        // Cari / müşteri
        ["CurrAccCode"] = "Cari Kodu",
        ["CurrAccDescription"] = "Cari Adı",
        ["CustomerName"] = "Müşteri",
        ["Customer"] = "Müşteri",
        ["FullName"] = "Ad Soyad",
        ["Phone"] = "Telefon",
        ["Mail"] = "E-posta",
        ["Email"] = "E-posta",
        ["CommAddress"] = "İletişim",
        ["Address"] = "Adres",
        ["AddressTypeDescription"] = "Adres Tipi",
        ["City"] = "Şehir",
        ["CityDescription"] = "Şehir",
        ["StateDescription"] = "Bölge",
        ["CountryDescription"] = "Ülke",
        ["District"] = "İlçe",
        ["DistrictDescription"] = "İlçe",

        // Ürün / stok
        ["Item"] = "Ürün",
        ["ItemCode"] = "Ürün Kodu",
        ["ItemDescription"] = "Ürün Adı",
        ["ProductName"] = "Ürün Adı",
        ["ProductDescription"] = "Ürün Adı",
        ["ProductPhotoUrl"] = "Ürün Görseli",
        ["ColorCode"] = "Renk Kodu",
        ["ColorDescription"] = "Renk",
        ["ItemDim1Code"] = "Beden",
        ["Barcode"] = "Barkod",
        ["BarcodeTypeCode"] = "Barkod Tipi",
        ["OtherBarcodes"] = "Diğer Barkodlar",
        ["ShelfNo"] = "Raf",
        ["Shelves"] = "Raflar",
        ["Stock"] = "Stok",
        ["StockQty"] = "Stok",
        ["ShelfQty"] = "Raf Stoğu",
        ["TotalStockQty"] = "Toplam Stok",
        ["TotalShelfQty"] = "Toplam Raf Stoğu",
        ["InQty"] = "Giren",
        ["OutQty"] = "Çıkan",
        ["Difference"] = "Fark",
        ["VariantCount"] = "Varyant Adedi",
        ["ColorCount"] = "Renk Adedi",
        ["SizeCount"] = "Beden Adedi",
        ["WarehouseCount"] = "Depo Adedi",

        // Depo / ofis
        ["WarehouseCode"] = "Depo Kodu",
        ["WarehouseDescription"] = "Depo",
        ["FromWarehouseCode"] = "Çıkış Deposu Kodu",
        ["ToWarehouseCode"] = "Giriş Deposu Kodu",
        ["ToWarehouseDescription"] = "Giriş Deposu",
        ["OfficeCode"] = "Ofis Kodu",
        ["OfficeDescription"] = "Ofis",
        ["StoreCode"] = "Mağaza Kodu",
        ["StoreDescription"] = "Mağaza",

        // Belgeler
        ["OrderNumber"] = "Sipariş No",
        ["OrderNo"] = "Sipariş No",
        ["OrderId"] = "Sipariş ID",
        ["OrderNumbers"] = "Sipariş Numaraları",
        ["SiteOrderNumber"] = "Site Sipariş No",
        ["OrderDate"] = "Sipariş Tarihi",
        ["OrderTime"] = "Sipariş Saati",
        ["InvoiceNumber"] = "Fatura No",
        ["InvoiceNumbers"] = "Fatura Numaraları",
        ["EInvoiceNumber"] = "E-Fatura No",
        ["InvoiceDate"] = "Fatura Tarihi",
        ["InvoiceTime"] = "Fatura Saati",
        ["InvoiceUrl"] = "Fatura Linki",
        ["ShippingNumber"] = "İrsaliye No",
        ["ShippingNumbers"] = "İrsaliye Numaraları",
        ["ShippingDate"] = "İrsaliye Tarihi",
        ["ShippingTime"] = "İrsaliye Saati",
        ["ShipmentType"] = "İrsaliye Tipi",
        ["InnerNumber"] = "İç İşlem No",
        ["OperationDate"] = "İşlem Tarihi",
        ["OperationTime"] = "İşlem Saati",
        ["DocumentType"] = "Belge Tipi",
        ["DocumentNumber"] = "Belge No",
        ["DocumentDate"] = "Belge Tarihi",
        ["DocumentTime"] = "Belge Saati",
        ["Reference"] = "Referans",
        ["LineStatus"] = "Satır Durumu",
        ["IsReturn"] = "İade",
        ["IsClosed"] = "Kapalı",
        ["IsBlocked"] = "Engelli",
        ["CargoTrackingUrl"] = "Kargo Takip Linki",
        ["LineCount"] = "Satır Adedi",

        // Adet / tutar
        ["Qty"] = "Miktar",
        ["Qty1"] = "Miktar",
        ["Quantity"] = "Miktar",
        ["TotalQty"] = "Toplam Miktar",
        ["OrderQty"] = "Sipariş Adedi",
        ["CancelQty"] = "İptal Adedi",
        ["CancelQty1"] = "İptal Adedi",
        ["ShippedQty"] = "Sevk Adedi",
        ["InvoicedQty"] = "Faturalanan Adet",
        ["RemainingQty"] = "Kalan Adet",
        ["NetQty"] = "Net Adet",
        ["Price"] = "Fiyat",
        ["TotalPrice"] = "Toplam Tutar",
        ["Amount"] = "Tutar",
        ["NetAmount"] = "Net Tutar",
        ["Loc_NetAmount"] = "Net Tutar (Yerel)",
        ["NetLineTotal"] = "Satır Tutarı",
        ["PriceCurrencyCode"] = "Para Birimi",
        ["CurrencyCode"] = "Para Birimi",
        ["Currency"] = "Para Birimi",

        // Ortak
        ["Name"] = "Ad",
        ["Title"] = "Başlık",
        ["Description"] = "Açıklama",
        ["InternalDescription"] = "Dahili Açıklama",
        ["Status"] = "Durum",
        ["Operation"] = "İşlem",
        ["PaymentStatus"] = "Ödeme Durumu",
        ["Bank"] = "Banka",
        ["Installments"] = "Taksit",
        ["ItemQuantity"] = "Ürün Adedi",
        ["Error"] = "Hata",
        ["Message"] = "Mesaj",
        ["Comment"] = "Yorum",
        ["Rating"] = "Puan",
        ["Date"] = "Tarih",
        ["CreatedDate"] = "Oluşturma Tarihi",
        ["CreatedAt"] = "Oluşturma Tarihi",
        ["UpdatedDate"] = "Güncelleme Tarihi"
    };

    internal static string Resolve(string name)
        => string.Join(" ", name.Split('.').Select(part => Headers.GetValueOrDefault(part) ?? SplitWords(part)));

    private static string SplitWords(string name)
    {
        var words = WordBoundaryPattern().Replace(name.Replace('_', ' '), " ").Trim();
        return words.Length == 0 ? name : char.ToUpperInvariant(words[0]) + words[1..];
    }

    [GeneratedRegex(@"(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordBoundaryPattern();
}
