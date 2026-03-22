using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TicimaxOrderService;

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
}

/// <summary>
/// Ticimax sipariş sorgulama sonucu.
/// </summary>
public record TicimaxGetOrderResult(
    bool Success,
    string Message,
    TicimaxOrderDetail? Order);

/// <summary>
/// Ticimax'ten dönen sipariş detayı.
/// </summary>
public record TicimaxOrderDetail(
    // Kimlik
    int Id,
    string? SiparisNo,
    string? SiparisKodu,
    string? ReferansNo,

    // Durum
    int Durum,
    string? SiparisDurumu,

    // Tarihler
    DateTime SiparisTarihi,
    DateTime TeslimatGunu,
    string? TeslimatSaati,

    // Müşteri
    string? AdSoyad,
    string? UyeAdi,
    string? UyeSoyadi,
    string? Mail,

    // Tutarlar
    double ToplamTutar,
    double SiparisToplamTutari,
    double Tutar,
    double ToplamKdv,
    double KargoTutari,
    double IndirimTutari,
    double OdenenTutar,
    double Maliyet,
    double HediyeCekiTutari,
    double HediyePaketiTutari,
    double OzellestirmeTutari,
    string? ParaBirimi,

    // Kargo
    string? KargoTakipNo,
    string? KargoTakipLink,
    List<WebSiparisKargo>? KargoTakipNumaralari,

    // Adresler
    TeslimatAdres? TeslimatAdresi,
    FaturaAdres? FaturaAdresi,

    // Fatura
    DateTime FaturaTarihi,
    string? FaturaUUID,
    string? FaturaUrl,
    string? EFaturaUrl,

    // Ödeme & Pazaryeri
    List<WebSiparisOdeme>? Odemeler,
    string? OdemeLinki,
    bool IsMarketplace,

    // Ürünler & Kampanyalar
    List<WebSiparisUrun>? Urunler,
    List<WebSiparisKampanya>? Kampanyalar,

    // Hediye
    bool HediyePaketiVar,
    string? HediyePaketiAliciAdi,
    string? HediyePaketiGondericiAdi,
    string? HediyePaketiNotu,
    string? HediyeCeki,

    // Diğer
    string? SiparisNotu,
    string? SiparisKaynagi,
    string? SiparisDili,
    int Kaynak);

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

/// <summary>
/// Ticimax hediye çeki oluşturma isteği.
/// IndirimTipi: 0 = Tutar (TL), 1 = Yüzde (%).
/// </summary>
public record TicimaxCreateGiftCertificateRequest
{
    /// <summary>Hediye çeki kodu (boş bırakılırsa Ticimax otomatik üretir).</summary>
    public string? Kod { get; init; }

    /// <summary>İndirim değeri (tutar veya yüzde).</summary>
    public double IndirimDegeri { get; init; }

    /// <summary>İndirim tipi: 0 = Tutar (TL), 1 = Yüzde (%).</summary>
    public int IndirimTipi { get; init; }

    /// <summary>Geçerlilik başlangıç tarihi.</summary>
    public DateTime TarihBaslangic { get; init; }

    /// <summary>Geçerlilik bitiş tarihi.</summary>
    public DateTime TarihBitis { get; init; }

    /// <summary>Toplam kullanım sayısı.</summary>
    public int KullanimSayisi { get; init; } = 1;

    /// <summary>Üye başına maksimum kullanım sayısı.</summary>
    public int UyeMaksimumKullanimSayisi { get; init; } = 1;

    /// <summary>Belirli bir üyeye özel ise Ticimax üye ID'si.</summary>
    public int? UyeId { get; init; }

    /// <summary>Üye adı (opsiyonel).</summary>
    public string? UyeAdi { get; init; }

    /// <summary>Grup adı / açıklama.</summary>
    public string? GrupAdi { get; init; }

    /// <summary>Minimum ürün tutarı koşulu.</summary>
    public double MinimumUrunTutari { get; init; }

    /// <summary>Kargo ücretsiz mi?</summary>
    public bool KargoUcretsiz { get; init; }

    /// <summary>İndirimli ürünlerle kullanılabilir mi?</summary>
    public bool IndirimliUrunleKullanilabilir { get; init; } = true;

    /// <summary>Başka kampanyalarla birleştirilebilir mi?</summary>
    public bool BaskaKampanyalarlaBilestirilebilir { get; init; }

    /// <summary>Web'de aktif mi?</summary>
    public bool WebAktif { get; init; } = true;

    /// <summary>Mobil'de aktif mi?</summary>
    public bool MobilAktif { get; init; } = true;

    /// <summary>Android'de aktif mi?</summary>
    public bool AndroidAktif { get; init; } = true;

    /// <summary>iOS'ta aktif mi?</summary>
    public bool IOSAktif { get; init; } = true;
}

/// <summary>
/// Ticimax hediye çeki oluşturma sonucu.
/// </summary>
public record TicimaxCreateGiftCertificateResult(
    bool Success,
    string Message,
    int? HediyeCekiId,
    string? HediyeCekiKodu);
