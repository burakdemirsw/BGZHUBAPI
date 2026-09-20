namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ticimax sipariş durum güncelleme sorgu parametreleri.
/// </summary>
public sealed record TicimaxOrderStatusUpdateQuery(
    int? OrderId = null,
    string? OrderNumber = null,
    int Status = 0,
    string? CargoTrackingNo = null,
    string? CargoTrackingLink = null,
    bool SendMailNotification = false);
