using System;

namespace Wms.Application.DTOs.Warehouse
{
    /// <summary>Depo yanıt modeli. OfficeDescription ana koddan değil, ofis tablosundan gelir.</summary>
    public record WarehouseResponse(
        Guid Id,
        Guid CompanyId,
        string OfficeCode,
        string? OfficeDescription,
        string WarehouseCode,
        string WarehouseDescription,
        byte WarehouseTypeCode,
        bool IsDefault,
        bool IsActive,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>
    /// Depo açma isteği. Depo kodu istekle gelmez: <c>1-{WarehouseTypeCode}-{sıra}</c> biçiminde
    /// WmsCodeSequences üzerinden üretilir (müşteri kodu ve sipariş numarasıyla aynı desen).
    /// </summary>
    public record CreateWarehouseRequest(
        Guid CompanyId,
        string OfficeCode,
        string WarehouseDescription,
        byte WarehouseTypeCode,
        bool IsDefault,
        bool IsActive);

    public record UpdateWarehouseRequest(
        string OfficeCode,
        string WarehouseDescription,
        byte WarehouseTypeCode,
        bool IsDefault,
        bool IsActive);
}
