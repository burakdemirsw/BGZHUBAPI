using System.Collections.Generic;

namespace Storefront.Application.DTOs.Widget;

/// <summary>Açık gün: Day 1 Pazartesi ... 7 Pazar; saatler Türkiye saatiyle "HH:mm".</summary>
public record StorefrontWorkingDay(int Day, string OpenTime, string CloseTime);

/// <summary>
/// Müşteri temsilcisi mesai saatleri (panel). Days'te olmayan gün kapalıdır. OutOfHoursMessage: mesai dışında temsilciye
/// yazan ziyaretçiye giden metin (en fazla 300 karakter; boşsa hazır metin), altına mesai saatleri eklenir.
/// </summary>
public record StorefrontWorkingHoursSettings(
    bool IsEnabled,
    IReadOnlyList<StorefrontWorkingDay> Days,
    string? OutOfHoursMessage);

/// <summary>
/// Asistana verilen mesai bilgisi (ziyaretçi sorunca söyler). Summary: "Pazartesi–Cuma 09:00–18:00"; NextOpening: kapalıyken
/// bir sonraki mesainin başlangıcı ("yarın 09:00"), açıkken null.
/// </summary>
public record StorefrontWorkingHoursInfo(bool IsOpen, string Summary, string? NextOpening);
