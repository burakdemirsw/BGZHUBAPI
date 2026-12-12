namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// İade edilebilir adet hesabında kullanılan sipariş satırı: sağlayıcının satır kimliği, barkodu ve
/// iade edilebilecek en fazla adet. Satır kimliği iade talebi satırındaki <c>ExternalClaimLineId</c> ile
/// eşlenir; kimliği olmayan eski talep satırları barkoddan eşlenir. Kimlik sağlayıcıya göre sayı
/// (Ticimax) ya da metin (ikas) olduğu için metin tutulur.
/// </summary>
public sealed record OrderReturnLineReference(
    string LineId,
    string? Barcode,
    int Quantity);
