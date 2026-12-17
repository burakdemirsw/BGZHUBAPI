using System.Collections.Generic;
using TicimaxOrderService;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>Ticimax sipariş durumlarının kullanıcıya gösterilen Türkçe adları (AI Sohbet, Sipariş Takip &amp; İade, asistanın raporu).</summary>
public static class TicimaxOrderStatusNames
{
    public static readonly IReadOnlyDictionary<WebSiparisDurumlari, string> All = new Dictionary<WebSiparisDurumlari, string>
    {
        [WebSiparisDurumlari.OnSiparis] = "Ön sipariş",
        [WebSiparisDurumlari.OnayBekliyor] = "Onay bekliyor",
        [WebSiparisDurumlari.Onaylandi] = "Onaylandı",
        [WebSiparisDurumlari.OdemeBekliyor] = "Ödeme bekliyor",
        [WebSiparisDurumlari.Paketleniyor] = "Paketleniyor",
        [WebSiparisDurumlari.TedarikEdiliyor] = "Tedarik ediliyor",
        [WebSiparisDurumlari.KargoyaVerildi] = "Kargoya verildi",
        [WebSiparisDurumlari.TeslimEdildi] = "Teslim edildi",
        [WebSiparisDurumlari.Iptal] = "İptal",
        [WebSiparisDurumlari.Iade] = "İade",
        [WebSiparisDurumlari.Silinmis] = "Silinmiş",
        [WebSiparisDurumlari.IadeTalepAlindi] = "İade talebi alındı",
        [WebSiparisDurumlari.IadeUlastiOdemeYapilacak] = "İade ulaştı, ödeme yapılacak",
        [WebSiparisDurumlari.IadeOdemeYapildi] = "İade ödemesi yapıldı",
        [WebSiparisDurumlari.TeslimOncesiIptal] = "Teslim öncesi iptal",
        [WebSiparisDurumlari.IptalTalebi] = "İptal talebi",
        [WebSiparisDurumlari.KismiIadeTalebi] = "Kısmi iade talebi",
        [WebSiparisDurumlari.KismiIadeYapildi] = "Kısmi iade yapıldı",
        [WebSiparisDurumlari.TeslimEdilemedi] = "Teslim edilemedi"
    };
}
