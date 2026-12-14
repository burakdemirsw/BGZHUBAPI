using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Ai.Application.DTOs.Ai;
using Extension.Application.DTOs.Marketplace;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// DHL, Hepsijet, Yurtiçi, Aras ve Sürat kargo servislerinin kendine özgü takip cevaplarını
/// <see cref="CargoTrackingCard"/> ortak modeline dönüştürür. Böylece hangi kargo firmasından
/// geldiğine bakılmaksızın UI tarafında tek bir kart bileşeniyle gösterilebilir.
/// </summary>
public static class CargoTrackingCardMapper
{
    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] TurkishDateFormats =
    [
        "dd.MM.yyyy HH:mm:ss",
        "dd.MM.yyyy HH:mm",
        "dd.MM.yyyy",
        "d.M.yyyy HH:mm:ss",
        "d.M.yyyy HH:mm",
        "d.M.yyyy",
        // DHL tireli döner ("14-12-2026 13:01:25").
        "dd-MM-yyyy HH:mm:ss",
        "dd-MM-yyyy HH:mm",
        "dd-MM-yyyy"
    ];

    // ══════════════════════════════════════════════════════════════
    // DHL
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// DHL durum listesini gönderi bazında gruplar; en güncel durum kartın ana durumu, tümü hareket geçmişi olur.
    /// </summary>
    public static List<CargoTrackingCard> ToTrackingCards(this DhlPackageStatusResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return (response.Statuses ?? [])
            .GroupBy(s => s.ShipmentId ?? string.Empty)
            .Select(group =>
            {
                var events = group
                    .Select(s => new CargoTrackingEvent(Status: s.StatusName, StatusCode: s.StatusCode, Date: ParseDate(s.StatusDate)))
                    .OrderByDescending(e => e.Date)
                    .ToList();
                var latest = group.OrderByDescending(s => ParseDate(s.StatusDate)).First();
                var deliveryDate = group.Select(s => ParseDate(s.DeliveryDate)).FirstOrDefault(d => d.HasValue);

                return new CargoTrackingCard(
                    Provider: "dhlcargo",
                    TrackingNumber: group.Key,
                    Status: latest.StatusName,
                    StatusCode: latest.StatusCode,
                    StatusDate: ParseDate(latest.StatusDate),
                    IsDelivered: latest.IsDelivered ?? (deliveryDate.HasValue || IsDeliveredStatus(latest.StatusName)),
                    DeliveryDate: deliveryDate,
                    ReceiverName: group.Select(s => s.RecipientName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                    Events: events);
            })
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════
    // Hepsijet
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Hepsijet barkod bazlı takip verisini ortak modele çevirir; hareket listesindeki en güncel kayıt kartın ana durumu olur.
    /// </summary>
    public static List<CargoTrackingCard> ToTrackingCards(this HepsijetTrackingData response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return (response.Data ?? [])
            .Select(item =>
            {
                var events = (item.Details ?? [])
                    .Select(d => new CargoTrackingEvent(
                        Status: d.IntegrationStatus,
                        Date: ParseDate(d.TransactionDate),
                        Location: d.TransactionLocation))
                    .OrderByDescending(e => e.Date)
                    .ToList();
                var latest = events.FirstOrDefault();
                var isDelivered = IsDeliveredStatus(latest?.Status);

                return new CargoTrackingCard(
                    Provider: "hepsijetcargo",
                    TrackingNumber: item.Barcode ?? string.Empty,
                    Status: latest?.Status,
                    StatusDate: latest?.Date,
                    IsDelivered: isDelivered,
                    DeliveryDate: isDelivered ? latest?.Date : null,
                    Events: events);
            })
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════
    // Yurtiçi
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Yurtiçi teslimat detaylarını ortak modele çevirir. operationStatus kod olarak döner (DLV = teslim edildi).
    /// </summary>
    public static List<CargoTrackingCard> ToTrackingCards(this YurticiTrackingResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return (response.ShippingDeliveryVO?.ShippingDeliveryDetailVO ?? [])
            .Select(detail => new CargoTrackingCard(
                Provider: "yurticicargo",
                TrackingNumber: detail.CargoKey ?? string.Empty,
                Status: ToYurticiStatusText(detail.OperationStatus),
                StatusCode: detail.OperationStatus,
                IsDelivered: string.Equals(detail.OperationStatus, "DLV", StringComparison.OrdinalIgnoreCase),
                Message: string.IsNullOrWhiteSpace(detail.ErrMessage) ? response.ShippingDeliveryVO?.OutResult : detail.ErrMessage))
            .ToList();
    }

    private static string? ToYurticiStatusText(string? operationStatus) => operationStatus?.ToUpperInvariant() switch
    {
        "NOP" => "Gönderi işlem görmedi",
        "IND" => "Gönderi teslimatta",
        "ISR" => "Gönderi işlem gördü, faturası henüz düzenlenmedi",
        "CNL" => "Gönderi iptal edildi",
        "ISC" => "Gönderi daha önce iptal edildi",
        "DLV" => "Gönderi teslim edildi",
        "BI" => "Gönderi alıcıya iade edildi",
        _ => operationStatus
    };

    // ══════════════════════════════════════════════════════════════
    // Aras
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Aras servisinin döndürdüğü ham XML'deki (GetQueryXML veya GetCargoInfo diffgram) satırları ortak modele çevirir.
    /// Aras kolon adları sorgu tipine göre değiştiği için bilinen aday kolon adları sırayla denenir.
    /// </summary>
    public static List<CargoTrackingCard> ToTrackingCards(this ArasTrackingResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        var xml = response.Xml ?? response.DiffgramXml;
        if (string.IsNullOrWhiteSpace(xml))
            return [];

        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (XmlException)
        {
            return [];
        }

        // Satır = alt elemanlarının hepsi yaprak olan eleman (DataSet tablolarının XML karşılığı).
        var rows = document.Descendants()
            .Where(e => e.HasElements && e.Elements().All(child => !child.HasElements))
            .ToList();

        return rows.Select(row =>
        {
            var status = ReadColumn(row, "DURUMU", "DURUM", "KARGO_DURUMU", "DURUM_ACIKLAMA");
            var deliveryDate = ParseDate(ReadColumn(row, "TESLIM_TARIHI"));

            return new CargoTrackingCard(
                Provider: "arascargo",
                TrackingNumber: ReadColumn(row, "KARGO_TAKIP_NO", "TAKIP_NO") ?? response.TrackingNumber ?? response.IntegrationCode ?? string.Empty,
                Status: status,
                StatusCode: ReadColumn(row, "DURUM_KODU", "DURUM_KOD"),
                StatusDate: ParseDate(ReadColumn(row, "ISLEM_TARIHI", "SON_ISLEM_TARIHI", "TARIH")),
                IsDelivered: deliveryDate.HasValue || IsDeliveredStatus(status),
                DeliveryDate: deliveryDate,
                SenderName: ReadColumn(row, "GONDERICI", "GONDERICI_ADI"),
                ReceiverName: ReadColumn(row, "ALICI", "ALICI_ADI", "TESLIM_ALAN"));
        }).ToList();
    }

    private static string? ReadColumn(XElement row, params string[] candidateNames)
    {
        foreach (var name in candidateNames)
        {
            var value = row.Elements()
                .FirstOrDefault(e => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))?
                .Value;

            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        return null;
    }

    // ══════════════════════════════════════════════════════════════
    // Sürat
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sürat gönderi listesini ortak modele çevirir.
    /// </summary>
    public static List<CargoTrackingCard> ToTrackingCards(this SuratTrackingResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return (response.Gonderiler ?? [])
            .Select(shipment => new CargoTrackingCard(
                Provider: "suratcargo",
                TrackingNumber: shipment.KargoNo ?? string.Empty,
                Status: shipment.Durum,
                IsDelivered: IsDeliveredStatus(shipment.Durum),
                SenderName: shipment.GondericiAdi,
                ReceiverName: shipment.AliciAdi))
            .ToList();
    }

    // ══════════════════════════════════════════════════════════════
    // Ortak yardımcılar
    // ══════════════════════════════════════════════════════════════

    // Firmalar teslim durumunu ayrı bir alan yerine serbest metinle döndürebildiği için metinden çıkarım yapılır.
    private static bool IsDeliveredStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return false;

        var normalized = status.ToLower(TurkishCulture);
        return normalized.Contains("teslim edildi") || normalized.Contains("delivered");
    }

    // Kargo firmaları tarihleri hem Türkçe (dd.MM.yyyy) hem ISO formatında döndürebiliyor. Türkçe format önce denenir;
    // invariant culture "05.03.2026" değerini ay/gün sırasıyla yanlış okuyabilir.
    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();

        if (DateTime.TryParseExact(trimmed, TurkishDateFormats, TurkishCulture, DateTimeStyles.None, out var turkishDate))
            return turkishDate;

        return DateTime.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var isoDate) ? isoDate : null;
    }
}
