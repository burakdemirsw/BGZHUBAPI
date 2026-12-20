using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// Kodla tutulan alanların açıklamalarını (TR) toplu okur. Ekran servisleri önce sayfayı/kaydı çeker,
    /// sonra yalnızca geçen kodların açıklamasını tek sorguda alır; böylece her satır için ayrı join yazılmaz.
    /// Dönen sözlükler kodlarda büyük/küçük harf duyarsızdır (SQL Server collation'ı ile aynı davranış).
    /// </summary>
    internal static class WmsDescriptionLookups
    {
        private const string Lang = WmsDefaults.LangCode;

        public static string? Describe(this IReadOnlyDictionary<string, string> map, string? code) =>
            code is not null && map.TryGetValue(code, out var description) ? description : null;

        public static string? Describe(this IReadOnlyDictionary<byte, string> map, byte code) =>
            map.TryGetValue(code, out var description) ? description : null;

        public static string? Describe(this IReadOnlyDictionary<Guid, string> map, Guid id) =>
            map.TryGetValue(id, out var description) ? description : null;

        /// <summary>Renk/beden gibi boş olabilen kodları eşler: iki taraf da boşsa aynı sayılır.</summary>
        public static bool SameCode(string? left, string? right) =>
            string.Equals(left ?? string.Empty, right ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        public static List<string> DistinctCodes(IEnumerable<string?> codes) =>
            codes.Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

        // ══════════════════════════════════════════════════════════════
        // Şirketten bağımsız kod tabloları (küçük; tamamı okunur)
        // ══════════════════════════════════════════════════════════════

        public static async Task<Dictionary<byte, string>> GetOrderStatusDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToByteMap(await context.Set<WmsOrderStatusDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.StatusCode, d.StatusDescription })
                .ToListAsync(cancellationToken), r => r.StatusCode, r => r.StatusDescription);

        public static async Task<Dictionary<byte, string>> GetOrderTypeDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToByteMap(await context.Set<WmsOrderTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.OrderTypeCode, d.OrderTypeDescription })
                .ToListAsync(cancellationToken), r => r.OrderTypeCode, r => r.OrderTypeDescription);

        /// <summary>
        /// İade durumunun adı ayrı açıklama tablosunda değil kod tablosunun kendisindedir. Tablo Sipariş Takip &amp; İade'nindir:
        /// yalnız ana veritabanında durur, firma veritabanında kopyası yoktur.
        /// </summary>
        public static async Task<Dictionary<byte, string>> GetClaimStatusDescriptionsAsync(this WmsHubDbContext context, CancellationToken cancellationToken) =>
            ToByteMap(await context.Set<WmsReturnClaimStatus>().AsNoTracking()
                .Select(d => new { d.StatusCode, d.StatusDescription })
                .ToListAsync(cancellationToken), r => r.StatusCode, r => r.StatusDescription);

        public static async Task<Dictionary<byte, string>> GetCurrAccTypeDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToByteMap(await context.Set<WmsCurrAccTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.CurrAccTypeCode, d.CurrAccTypeDescription })
                .ToListAsync(cancellationToken), r => r.CurrAccTypeCode, r => r.CurrAccTypeDescription);

        public static async Task<Dictionary<byte, string>> GetItemTypeDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToByteMap(await context.Set<WmsItemTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.ItemTypeCode, d.ItemTypeDescription })
                .ToListAsync(cancellationToken), r => r.ItemTypeCode, r => r.ItemTypeDescription);

        public static async Task<Dictionary<byte, string>> GetCommunicationTypeDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToByteMap(await context.Set<WmsCommunicationTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.CommunicationTypeCode, d.CommunicationTypeDescription })
                .ToListAsync(cancellationToken), r => r.CommunicationTypeCode, r => r.CommunicationTypeDescription);

        public static async Task<Dictionary<string, string>> GetProcessDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToCodeMap(await context.Set<WmsProcessDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.ProcessCode, d.ProcessDescription })
                .ToListAsync(cancellationToken), r => r.ProcessCode, r => r.ProcessDescription);

        public static async Task<Dictionary<string, string>> GetPaymentMethodDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToCodeMap(await context.Set<WmsPaymentMethodDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.PaymentMethodCode, d.PaymentMethodDescription })
                .ToListAsync(cancellationToken), r => r.PaymentMethodCode, r => r.PaymentMethodDescription);

        public static async Task<Dictionary<string, string>> GetShipmentMethodDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToCodeMap(await context.Set<WmsShipmentMethodDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.ShipmentMethodCode, d.ShipmentMethodDescription })
                .ToListAsync(cancellationToken), r => r.ShipmentMethodCode, r => r.ShipmentMethodDescription);

        public static async Task<Dictionary<string, string>> GetBarcodeTypeDescriptionsAsync(this WmsDbContext context, CancellationToken cancellationToken) =>
            ToCodeMap(await context.Set<WmsItemBarcodeTypeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang)
                .Select(d => new { d.BarcodeTypeCode, d.BarcodeTypeDescription })
                .ToListAsync(cancellationToken), r => r.BarcodeTypeCode, r => r.BarcodeTypeDescription);

        // ══════════════════════════════════════════════════════════════
        // Şirketten bağımsız, büyük kod tabloları (yalnızca geçen kodlar okunur)
        // ══════════════════════════════════════════════════════════════

        public static async Task<Dictionary<string, string>> GetCurrencyDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsCurrencyDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.CurrencyCode))
                .Select(d => new { d.CurrencyCode, d.CurrencyDescription })
                .ToListAsync(cancellationToken), r => r.CurrencyCode, r => r.CurrencyDescription);

        public static async Task<Dictionary<string, string>> GetCountryDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsCountryDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.CountryCode))
                .Select(d => new { d.CountryCode, d.CountryDescription })
                .ToListAsync(cancellationToken), r => r.CountryCode, r => r.CountryDescription);

        public static async Task<Dictionary<string, string>> GetStateDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsStateDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.StateCode))
                .Select(d => new { d.StateCode, d.StateDescription })
                .ToListAsync(cancellationToken), r => r.StateCode, r => r.StateDescription);

        public static async Task<Dictionary<string, string>> GetCityDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsCityDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.CityCode))
                .Select(d => new { d.CityCode, d.CityDescription })
                .ToListAsync(cancellationToken), r => r.CityCode, r => r.CityDescription);

        public static async Task<Dictionary<string, string>> GetDistrictDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsDistrictDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.DistrictCode))
                .Select(d => new { d.DistrictCode, d.DistrictDescription })
                .ToListAsync(cancellationToken), r => r.DistrictCode, r => r.DistrictDescription);

        public static async Task<Dictionary<string, string>> GetTaxOfficeDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsTaxOfficeDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.TaxOfficeCode))
                .Select(d => new { d.TaxOfficeCode, d.TaxOfficeDescription })
                .ToListAsync(cancellationToken), r => r.TaxOfficeCode, r => r.TaxOfficeDescription);

        public static async Task<Dictionary<string, string>> GetBasePriceDescriptionsAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsBasePriceDesc>().AsNoTracking()
                .Where(d => d.LangCode == Lang && codes.Contains(d.BasePriceCode))
                .Select(d => new { d.BasePriceCode, d.BasePriceDescription })
                .ToListAsync(cancellationToken), r => r.BasePriceCode, r => r.BasePriceDescription);

        // ══════════════════════════════════════════════════════════════
        // Şirkete ait kod tabloları
        // ══════════════════════════════════════════════════════════════

        public static async Task<Dictionary<string, string>> GetOfficeDescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsOfficeDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && codes.Contains(d.OfficeCode))
                .Select(d => new { d.OfficeCode, d.OfficeDescription })
                .ToListAsync(cancellationToken), r => r.OfficeCode, r => r.OfficeDescription);

        public static async Task<Dictionary<string, string>> GetWarehouseDescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsWarehouseDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && codes.Contains(d.WarehouseCode))
                .Select(d => new { d.WarehouseCode, d.WarehouseDescription })
                .ToListAsync(cancellationToken), r => r.WarehouseCode, r => r.WarehouseDescription);

        public static async Task<Dictionary<string, string>> GetStoreDescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsStore>().AsNoTracking()
                .Where(s => s.CompanyId == companyId && codes.Contains(s.StoreCode))
                .Select(s => new { s.StoreCode, s.StoreDescription })
                .ToListAsync(cancellationToken), r => r.StoreCode, r => r.StoreDescription);

        public static async Task<Dictionary<string, string>> GetDeliveryCompanyDescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsDeliveryCompanyDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && codes.Contains(d.DeliveryCompanyCode))
                .Select(d => new { d.DeliveryCompanyCode, d.DeliveryCompanyDescription })
                .ToListAsync(cancellationToken), r => r.DeliveryCompanyCode, r => r.DeliveryCompanyDescription);

        public static async Task<Dictionary<string, string>> GetColorDescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsColorDesc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && codes.Contains(d.ColorCode))
                .Select(d => new { d.ColorCode, d.ColorDescription })
                .ToListAsync(cancellationToken), r => r.ColorCode, r => r.ColorDescription);

        public static async Task<Dictionary<string, string>> GetItemDim1DescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsItemDim1Desc>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && codes.Contains(d.ItemDim1Code))
                .Select(d => new { d.ItemDim1Code, d.ItemDim1Description })
                .ToListAsync(cancellationToken), r => r.ItemDim1Code, r => r.ItemDim1Description);

        public static async Task<Dictionary<string, string>> GetItemDescriptionsAsync(this WmsDbContext context, Guid companyId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<WmsItemDescription>().AsNoTracking()
                .Where(d => d.CompanyId == companyId && d.LangCode == Lang && codes.Contains(d.ItemCode))
                .Select(d => new { d.ItemCode, d.ItemDescription })
                .ToListAsync(cancellationToken), r => r.ItemCode, r => r.ItemDescription);

        // ══════════════════════════════════════════════════════════════
        // Ana sistem tabloları (salt okunur)
        // ══════════════════════════════════════════════════════════════

        public static async Task<Dictionary<string, string>> GetExtensionNamesAsync(this WmsDbContext context, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            codes.Count == 0 ? EmptyCodeMap() : ToCodeMap(await context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => codes.Contains(e.Code))
                .Select(e => new { e.Code, e.Name })
                .ToListAsync(cancellationToken), r => r.Code, r => r.Name);

        /// <summary>Audit kolonlarındaki kullanıcıların "Ad Soyad" bilgisi.</summary>
        public static async Task<Dictionary<Guid, string>> GetUserNamesAsync(this WmsDbContext context, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        {
            var users = await context.Set<UserRef>().AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.Name, u.LastName })
                .ToListAsync(cancellationToken);

            return users.ToDictionary(u => u.Id, u => $"{u.Name} {u.LastName}".Trim());
        }

        /// <summary>Adreslerde geçen ülke/il grubu/il/ilçe/vergi dairesi kodlarının açıklamalarını birlikte okur.</summary>
        public static async Task<WmsGeographyDescriptions> GetGeographyDescriptionsAsync(
            this WmsDbContext context,
            IEnumerable<string?> countryCodes,
            IEnumerable<string?> stateCodes,
            IEnumerable<string?> cityCodes,
            IEnumerable<string?> districtCodes,
            IEnumerable<string?> taxOfficeCodes,
            CancellationToken cancellationToken) =>
            new(await context.GetCountryDescriptionsAsync(DistinctCodes(countryCodes), cancellationToken),
                await context.GetStateDescriptionsAsync(DistinctCodes(stateCodes), cancellationToken),
                await context.GetCityDescriptionsAsync(DistinctCodes(cityCodes), cancellationToken),
                await context.GetDistrictDescriptionsAsync(DistinctCodes(districtCodes), cancellationToken),
                await context.GetTaxOfficeDescriptionsAsync(DistinctCodes(taxOfficeCodes), cancellationToken));

        private static Dictionary<string, string> EmptyCodeMap() => new(StringComparer.OrdinalIgnoreCase);

        private static Dictionary<string, string> ToCodeMap<T>(IEnumerable<T> rows, Func<T, string> keySelector, Func<T, string> valueSelector)
        {
            var map = EmptyCodeMap();
            foreach (var row in rows)
                map.TryAdd(keySelector(row), valueSelector(row));
            return map;
        }

        private static Dictionary<byte, string> ToByteMap<T>(IEnumerable<T> rows, Func<T, byte> keySelector, Func<T, string> valueSelector)
        {
            var map = new Dictionary<byte, string>();
            foreach (var row in rows)
                map.TryAdd(keySelector(row), valueSelector(row));
            return map;
        }
    }

    /// <summary>Adres coğrafi kodlarının açıklama sözlükleri.</summary>
    internal sealed record WmsGeographyDescriptions(
        Dictionary<string, string> Countries,
        Dictionary<string, string> States,
        Dictionary<string, string> Cities,
        Dictionary<string, string> Districts,
        Dictionary<string, string> TaxOffices);
}
