using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.Repositories;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>Ayarda seçili e-ticaret sitesi: eklenti kaydı, sağlayıcı kodu (küçük harf) ve adı.</summary>
internal sealed record OrderSmsSelectedSource(
    Guid CompanyExtensionId,
    string ProviderCode,
    string Name);

/// <summary>SMS metinleri ve durumlar siteye bağlıdır; panel uçları seçili siteyi buradan okur.</summary>
internal static class OrderSmsSourceSelection
{
    /// <summary>
    /// Şirketin ayarında seçili e-ticaret sitesi; seçilmediyse ya da eklenti başka şirketinse null. Eklentinin şirkette
    /// açık olması aranmaz: metinler site geçici olarak kapalıyken de düzenlenebilsin.
    /// </summary>
    public static async Task<OrderSmsSelectedSource?> GetSelectedSourceAsync(
        this IOrderSmsReferenceRepository referenceRepository,
        IOrderSmsRepository<OrderSmsSetting> settingRepository,
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var sourceId = await settingRepository
            .GetWhere(s => s.CompanyId == companyId, tracking: false)
            .Select(s => s.SourceCompanyExtensionId)
            .FirstOrDefaultAsync(cancellationToken);
        if (sourceId is not { } id)
            return null;

        var info = await referenceRepository.GetCompanyExtensionAsync(id, cancellationToken);
        if (info is null || info.CompanyId != companyId)
            return null;

        return new OrderSmsSelectedSource(info.CompanyExtensionId, OrderSmsProviderCode.Normalize(info.Code), info.Name);
    }
}
