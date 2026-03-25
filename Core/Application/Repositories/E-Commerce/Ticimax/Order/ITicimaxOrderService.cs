using System;
using System.Threading.Tasks;
using Application.DTOs.Ticimax;

namespace ExternalServices.Ticimax.Order;

/// <summary>
/// Ticimax sipariş işlemleri için servis arayüzü.
/// </summary>
public interface ITicimaxOrderService
{
    /// <summary>
    /// IntegrationUserId, CompanyId ve OrderId kullanarak Ticimax'a sipariş kaydeder.
    /// Başarılı olursa Order tablosundaki IntegrationOrderNo ve IntegrationOrderId değerlerini günceller.
    /// </summary>
    Task<TicimaxSaveOrderResult> SaveOrderToTicimaxAsync(Guid integrationUserId, Guid companyId, Guid orderId);

    /// <summary>
    /// Ticimax sipariş ID'si veya sipariş numarası ile sipariş detayını getirir.
    /// </summary>
    Task<TicimaxGetOrderResult> GetOrderFromTicimaxAsync(Guid integrationUserId, Guid companyId, int? ticimaxOrderId, string? ticimaxOrderNo);

    /// <summary>
    /// Ticimax'te hediye çeki oluşturur.
    /// </summary>
    Task<TicimaxCreateGiftCertificateResult> CreateGiftCertificateAsync(Guid integrationUserId, Guid companyId, TicimaxCreateGiftCertificateRequest request);

    /// <summary>
    /// Test amaçlı Ticimax bağlantısını ve veri çekimini doğrular. Son 1 günlük siparişleri çeker.
    /// Veri çekme sırasında hata oluşmazsa true döner; aksi halde false.
    /// </summary>
    Task<bool> TestTicimaxAsync(Guid integrationUserId, Guid companyId);

    /// <summary>
    /// Son X günlük kargo firmalarını Ticimax üzerinden getirir.
    /// Dönen liste benzersiz KargoFirmaId ve KargoFirmaTanımları içerir.
    /// </summary>
    Task<TicimaxGetShipmentsResult> GetCargoInfos(Guid integrationUserId, Guid companyId, int days = 15);
}
