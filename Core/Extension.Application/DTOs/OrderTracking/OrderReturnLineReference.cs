namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// İade edilebilir adet hesabında kullanılan sipariş satırı: sağlayıcının satır kimliği, barkodu ve
/// satın alınan adet. Satır kimliği iade talebi satırındaki <c>ExternalClaimLineId</c> ile eşlenir;
/// kimliği olmayan eski talep satırları barkoddan eşlenir.
/// </summary>
public sealed record OrderReturnLineReference(
    int LineId,
    string? Barcode,
    int Quantity);
