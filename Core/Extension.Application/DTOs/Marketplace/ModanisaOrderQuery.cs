using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Modanisa sipariş listeleme parametreleri (GET /orderListV2).
/// </summary>
/// <param name="StartDateTime">Başlangıç tarihi; aralık en fazla 7 gün. İkisi de boşsa son 7 gün sorgulanır.</param>
/// <param name="EndDateTime">Bitiş tarihi.</param>
/// <param name="OrderId">Tek bir sipariş numarası.</param>
/// <param name="PaymentStatus">approved, pending, rejected.</param>
/// <param name="DateType">Tarih filtresinin uygulanacağı alan: order (sipariş tarihi) veya payment (ödeme tarihi).</param>
/// <param name="Sort">ASC veya DESC.</param>
/// <param name="Page">1 tabanlı sayfa numarası.</param>
/// <param name="Size">Sayfa boyutu.</param>
public sealed record ModanisaOrderQuery(
    DateTime? StartDateTime = null,
    DateTime? EndDateTime = null,
    long? OrderId = null,
    string? PaymentStatus = null,
    string? DateType = null,
    string? Sort = null,
    int Page = 1,
    int Size = 100);
