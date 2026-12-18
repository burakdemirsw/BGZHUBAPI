using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using SmartAlerts.Application.DTOs;

namespace SmartAlerts.Application.Services;

/// <summary>Uygulamanın açılıp kapanması ve izlenecek siteler.</summary>
public interface ISmartAlertSettingService
{
    Task<SmartAlertOverviewResponse> GetOverviewAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ayarı kaydeder; uygulama kapanırsa süren uyarılar da kapanır. Yeni seçilen sitenin ürün listesi arka planda okunur.
    /// </summary>
    Task<SmartAlertOverviewResponse> SaveAsync(Guid userId, SaveSmartAlertSettingsRequest request, CancellationToken cancellationToken = default);

    /// <summary>Seçili sitelerin ürün listesini yeniden okutur (arka planda); bildirimi kaçan değişiklikler de bulunur.</summary>
    Task<SmartAlertOverviewResponse> RequestProductSyncAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Şirketin otomasyonları: konu → olay → koşullar.</summary>
public interface ISmartAlertAutomationService
{
    SmartAlertCatalogResponse GetCatalog();

    Task<List<SmartAlertAutomationResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Önce bütün değerler doğrulanır, sonra tek seferde yazılır.</summary>
    Task<SmartAlertAutomationResponse> SaveAsync(Guid userId, SaveSmartAlertAutomationRequest request, CancellationToken cancellationToken = default);

    Task<SmartAlertAutomationResponse> SetEnabledAsync(Guid userId, SetSmartAlertAutomationEnabledRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid userId, DeleteSmartAlertAutomationRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Şirketin adlandırdığı ürün grupları (ör. "Çok Satanlar"); otomasyonda ürün yerine seçilir.</summary>
public interface ISmartAlertProductGroupService
{
    Task<SmartAlertProductGroupListResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<SmartAlertProductGroupResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Önce ad ve ürünler doğrulanır, sonra tek seferde yazılır; grubu kullanan otomasyonlar değişikliği hemen görür.</summary>
    Task<SmartAlertProductGroupSummaryResponse> SaveAsync(Guid userId, SaveSmartAlertProductGroupRequest request, CancellationToken cancellationToken = default);

    /// <summary>Otomasyonda kullanılan grup silinmez.</summary>
    Task DeleteAsync(Guid userId, DeleteSmartAlertProductGroupRequest request, CancellationToken cancellationToken = default);
}

/// <summary>İzlenen sitelerin ürünleri; otomasyon için elle seçilir.</summary>
public interface ISmartAlertProductService
{
    Task<PagedResult<SmartAlertPickerProductResponse>> GetPagedAsync(Guid userId, SmartAlertProductPagedRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Gerçekleşen uyarılar.</summary>
public interface ISmartAlertService
{
    Task<PagedResult<SmartAlertResponse>> GetPagedAsync(Guid userId, SmartAlertPagedRequest request, CancellationToken cancellationToken = default);

    Task<SmartAlertResponse> DismissAsync(Guid userId, DismissSmartAlertRequest request, CancellationToken cancellationToken = default);
}
