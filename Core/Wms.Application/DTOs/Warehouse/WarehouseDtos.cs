using System;
using System.Collections.Generic;
using Wms.Application.DTOs.Common;

namespace Wms.Application.DTOs.Warehouse
{
    /// <summary>
    /// Depo yanıt modeli. Adlar dillere göre WmsWarehouseDesc / WmsOfficeDesc'tedir: WarehouseDescription ve OfficeDescription TR
    /// addır, Descriptions deponun bütün dillerdeki adları.
    /// </summary>
    public record WarehouseResponse(
        Guid Id,
        Guid CompanyId,
        string OfficeCode,
        string? OfficeDescription,
        string WarehouseCode,
        string? WarehouseDescription,
        IReadOnlyList<WmsDescriptionItem> Descriptions,
        byte WarehouseTypeCode,
        bool IsDefault,
        bool IsActive,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    /// <summary>
    /// Depo açma isteği. Depo kodu istekle gelmez: <c>1-{WarehouseTypeCode}-{sıra}</c> biçiminde
    /// WmsCodeSequences üzerinden üretilir (müşteri kodu ve sipariş numarasıyla aynı desen). Ad dillere göre gelir; TR zorunlu.
    /// </summary>
    public record CreateWarehouseRequest(
        Guid CompanyId,
        string OfficeCode,
        byte WarehouseTypeCode,
        bool IsDefault,
        bool IsActive,
        IReadOnlyList<WmsDescriptionItem>? Descriptions);

    /// <summary>Depo güncelleme. Descriptions verilmezse adlar değişmez.</summary>
    public record UpdateWarehouseRequest(
        string OfficeCode,
        byte WarehouseTypeCode,
        bool IsDefault,
        bool IsActive,
        IReadOnlyList<WmsDescriptionItem>? Descriptions);
}
