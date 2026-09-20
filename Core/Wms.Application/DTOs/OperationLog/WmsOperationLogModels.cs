using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.OperationLog
{
    /// <summary>
    /// Günlüğe yazılacak tek kayıt. Modül (ORDERIMPORT, INVOICE, STOCK ...) ve kaydı doğuran belge
    /// (ApplicationCode + ApplicationId) dışarıdan verilir; tablo tüm WMS modülleri için ortaktır.
    /// </summary>
    public sealed record WmsOperationLogEntry(
        Guid CompanyId,
        string ModuleCode,
        byte SeverityCode,
        string Message,
        string? Phase = null,
        string? Code = null,
        string? Detail = null,
        string? ApplicationCode = null,
        Guid? ApplicationId = null,
        string? ExtensionCode = null,
        Guid? CompanyExtensionId = null,
        Guid? InboxId = null,
        string? ExternalReference = null,
        long? DurationMs = null);

    public sealed record WmsOperationLogResponse(
        Guid Id,
        Guid CompanyId,
        string ModuleCode,
        byte SeverityCode,
        string? Phase,
        string? Code,
        string Message,
        string? Detail,
        string? ApplicationCode,
        Guid? ApplicationId,
        string? ExtensionCode,
        Guid? CompanyExtensionId,
        Guid? InboxId,
        string? ExternalReference,
        long? DurationMs,
        DateTime OccurredDate);

    /// <summary>Günlük sorgusu. Verilmeyen filtre uygulanmaz; sayfa boyutu en fazla 500'dür.</summary>
    public sealed record WmsOperationLogQuery(
        Guid CompanyId,
        string? ModuleCode = null,
        byte? SeverityCode = null,
        string? Phase = null,
        string? Code = null,
        string? ExtensionCode = null,
        Guid? ApplicationId = null,
        string? ExternalReference = null,
        DateTime? StartDate = null,
        DateTime? EndDate = null,
        int Page = 1,
        int PageSize = 50);

    public sealed record WmsOperationLogPage(
        int Page,
        int PageSize,
        int TotalCount,
        List<WmsOperationLogResponse> Items);
}
