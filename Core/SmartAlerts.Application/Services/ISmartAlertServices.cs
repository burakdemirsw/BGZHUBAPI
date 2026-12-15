using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using SmartAlerts.Application.DTOs;

namespace SmartAlerts.Application.Services;

/// <summary>Uygulamanın açılıp kapanması ve izlenecek satış kanalları.</summary>
public interface ISmartAlertSettingService
{
    Task<SmartAlertOverviewResponse> GetOverviewAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Ayarı kaydeder; uygulama kapanırsa süren uyarılar da kapanır.</summary>
    Task<SmartAlertOverviewResponse> SaveAsync(Guid userId, SaveSmartAlertSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Seçili kanalları sıraya alır; arka plan işi birkaç dakika içinde okur ve uyarıları yeniler.</summary>
    Task RequestCheckAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Uyarı durumlarının şirketteki seçimi, sınırları ve izlenecek ürünleri.</summary>
public interface ISmartAlertRuleService
{
    Task<List<SmartAlertRuleResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Önce bütün değerler doğrulanır, sonra tek seferde yazılır; güncel listeyi döner.</summary>
    Task<List<SmartAlertRuleResponse>> SaveAsync(Guid userId, SaveSmartAlertRulesRequest request, CancellationToken cancellationToken = default);
}

/// <summary>İzlenen sitelerin ürünleri; ürün bazlı uyarılar için elle seçilir.</summary>
public interface ISmartAlertProductService
{
    Task<PagedResult<SmartAlertProductResponse>> GetPagedAsync(Guid userId, SmartAlertProductPagedRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Gerçekleşen uyarılar.</summary>
public interface ISmartAlertService
{
    Task<PagedResult<SmartAlertResponse>> GetPagedAsync(Guid userId, SmartAlertPagedRequest request, CancellationToken cancellationToken = default);

    Task<SmartAlertResponse> DismissAsync(Guid userId, DismissSmartAlertRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Zamanı gelen şirketlerin kanallarını okur ve uyarılarını değerlendirir (arka plan işi).</summary>
public interface ISmartAlertCheckService
{
    /// <summary>Kontrol edilen şirket sayısını döner; bir şirketin hatası diğerlerini durdurmaz.</summary>
    Task<int> RunDueAsync(int? maxParallelism, CancellationToken cancellationToken = default);
}
