using System;
using System.Collections.Generic;

namespace Extension.Application.Services.Marketplace;

/// <summary>
/// Pazaryeri ve web sitelerinin durum kodlarının Türkçe karşılığı. Kod büyük / küçük harf ve ayraçtan bağımsız aranır
/// (READY_FOR_SHIPMENT, ReadyForShipment); sözlükte olmayan kod olduğu gibi döner.
/// </summary>
public static class MarketplaceStatusLabels
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        // Sipariş / paket
        ["Awaiting"] = "Onay bekliyor",
        ["Created"] = "Yeni",
        ["Open"] = "Açık",
        ["Picking"] = "Hazırlanıyor",
        ["BeingPrepared"] = "Hazırlanıyor",
        ["WaitingForApproval"] = "Onay bekliyor",
        ["WaitingForPayment"] = "Ödeme bekliyor",
        ["Invoiced"] = "Faturalandı",
        ["Packaged"] = "Paketlendi",
        ["UnPacked"] = "Paketi bölündü",
        ["ReadyForShipment"] = "Kargoya hazır",
        ["ReadyForPickUp"] = "Teslim almaya hazır",
        ["Shipped"] = "Kargoda",
        ["InTransit"] = "Kargoda",
        ["InCargo"] = "Kargoda",
        ["AtCollectionPoint"] = "Teslimat noktasında",
        ["Delivered"] = "Teslim edildi",
        ["UnDelivered"] = "Teslim edilemedi",
        ["UnableToDeliver"] = "Teslim edilemedi",
        ["Fulfilled"] = "Gönderildi",
        ["Unfulfilled"] = "Gönderilmedi",
        ["PartiallyFulfilled"] = "Kısmen gönderildi",
        ["PartiallyDelivered"] = "Kısmen teslim edildi",
        ["Cancelled"] = "İptal",
        ["Canceled"] = "İptal",
        ["CancelRequested"] = "İptal istendi",
        ["CancelRejected"] = "İptal reddedildi",
        ["PartiallyCancelled"] = "Kısmen iptal",
        ["UnSupplied"] = "Tedarik edilemedi",
        ["Returned"] = "İade",
        ["Refunded"] = "İade edildi",
        ["PartiallyRefunded"] = "Kısmen iade edildi",
        ["RefundRequested"] = "İade istendi",
        ["RefundRequestAccepted"] = "İade isteği kabul edildi",
        ["RefundRejected"] = "İade reddedildi",
        ["Draft"] = "Taslak",
        ["WaitingForPackaging"] = "Paketlenmeyi bekliyor",
        ["Planned"] = "Planlandı",

        // Ödeme
        ["Paid"] = "Ödendi",
        ["PartiallyPaid"] = "Kısmen ödendi",
        ["OverPaid"] = "Fazla ödendi",
        ["Pending"] = "Bekliyor",
        ["Waiting"] = "Bekliyor",
        ["Authorized"] = "Onaylandı",
        ["Voided"] = "Geçersiz",
        ["Success"] = "Başarılı",
        ["Failed"] = "Başarısız",

        // İade talebi
        ["WaitingInAction"] = "Onay bekliyor",
        ["Accepted"] = "Kabul edildi",
        ["Approved"] = "Onaylandı",
        ["Rejected"] = "Reddedildi",
        ["Unresolved"] = "İhtilaflı",
        ["InAnalysis"] = "İncelemede",
        ["WaitingFraudCheck"] = "Kontrol bekliyor",

        // Müşteri sorusu
        ["WaitingForAnswer"] = "Cevap bekliyor",
        ["Answered"] = "Cevaplandı",
        ["Unanswered"] = "Cevaplanmadı",
        ["Reported"] = "Bildirildi",

        // Ürün
        ["Active"] = "Aktif",
        ["Passive"] = "Pasif",
        ["Archived"] = "Arşivde"
    };

    /// <summary>Durum kodunun Türkçe adı; kod tanınmıyorsa kendisi.</summary>
    public static string Resolve(string status)
    {
        ArgumentNullException.ThrowIfNull(status);

        var code = status.Trim();
        return Labels.GetValueOrDefault(code.Replace("_", string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty), code);
    }
}
