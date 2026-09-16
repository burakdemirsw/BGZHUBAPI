using System;
using System.Collections.Generic;

namespace Application.DTOs.Marketplace;

/// <summary>
/// MNG, Hepsijet, Yurtiçi, Aras ve Sürat gibi farklı kargo entegrasyonlarından dönen takip
/// cevaplarının UI'da tek tip bir kart olarak gösterilebilmesi için ortak (normalize edilmiş) gönderi modeli.
/// </summary>
public sealed record CargoTrackingCard(
    string Provider,
    string TrackingNumber,
    string? Status = null,
    string? StatusCode = null,
    DateTime? StatusDate = null,
    bool IsDelivered = false,
    DateTime? DeliveryDate = null,
    string? SenderName = null,
    string? ReceiverName = null,
    string? Message = null,
    List<CargoTrackingEvent>? Events = null);

/// <summary>
/// Ortak gönderi kartındaki hareket (durum geçmişi) satırı.
/// </summary>
public sealed record CargoTrackingEvent(
    string? Status = null,
    string? StatusCode = null,
    DateTime? Date = null,
    string? Location = null);
