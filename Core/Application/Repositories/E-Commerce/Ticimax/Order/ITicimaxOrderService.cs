using System;
using System.Collections.Generic;
using System.Threading.Tasks;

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
}

/// <summary>
/// Ticimax sipariş kaydetme sonucu.
/// </summary>
public record TicimaxSaveOrderResult(
    int TicimaxOrderId,
    string? TicimaxOrderNo,
    bool Success,
    string Message);

/// <summary>
/// Ticimax sipariş kaydetme isteği.
/// </summary>
public record SaveOrderToTicimaxRequest
{
    public Guid IntegrationUserId { get; init; }
    public Guid CompanyId { get; init; }
    public Guid OrderId { get; init; }
    public required string BaseUrl { get; init; }
    public required string ClientSecret { get; init; }

    // Sipariş Bilgileri
    public int TicimaxCustomerId { get; init; }
    public int FaturaAdresId { get; init; }
    public int KargoAdresId { get; init; }
    public int KargoFirmaId { get; init; }
    public double IndirimTutari { get; init; }
    public double KargoTutari { get; init; }
    public string? ParaBirimi { get; init; }
    public string? SiparisKaynagi { get; init; }
    public string? SiparisNotu { get; init; }
    public double UrunTutari { get; init; }
    public double UrunTutariKdv { get; init; }

    // Ödeme Bilgileri
    public SaveOrderPaymentInfo Odeme { get; init; } = null!;

    // Ürün Listesi
    public List<SaveOrderProductInfo> Urunler { get; init; } = [];
}

/// <summary>
/// Ticimax sipariş ödeme bilgileri.
/// </summary>
public record SaveOrderPaymentInfo
{
    public double BankaKomisyonu { get; init; }
    public int? HavaleHesapId { get; init; }
    public double KapidaOdemeTutari { get; init; }
    public int OdemeDurumu { get; init; }
    public double OdemeIndirimi { get; init; }
    public string? OdemeNotu { get; init; }
    public int OdemeSecenekId { get; init; }
    public int OdemeTipi { get; init; }
    public int TaksitSayisi { get; init; }
    public DateTime? Tarih { get; init; }
    public double Tutar { get; init; }
}

/// <summary>
/// Ticimax sipariş ürün bilgileri.
/// </summary>
public record SaveOrderProductInfo
{
    public double Adet { get; init; }
    public int? KdvOrani { get; init; }
    public double? KdvTutari { get; init; }
    public double? Maliyet { get; init; }
    public double Tutar { get; init; }
    public int UrunId { get; init; }
}
