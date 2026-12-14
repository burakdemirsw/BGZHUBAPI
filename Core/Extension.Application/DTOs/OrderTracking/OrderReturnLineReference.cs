using System.Collections.Generic;
using System.Linq;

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
    int Quantity)
{
    /// <summary>
    /// İade edilebilir adedi olan her satır talep edilmiş mi? Adedi olmayan satır (ör. 1'den küçük ondalık adet,
    /// sağlayıcıda iptal edilmiş satır) hesaba katılmaz; hiç satır yoksa sipariş talep edilmiş sayılmaz.
    /// </summary>
    /// <param name="claimedQuantities">Satır kimliğine göre talep edilmiş adet.</param>
    public static bool AreAllClaimed(
        IReadOnlyCollection<OrderReturnLineReference> lines,
        IReadOnlyDictionary<string, int> claimedQuantities)
    {
        var returnableLines = lines.Where(line => line.Quantity > 0).ToList();

        return returnableLines.Count > 0
            && returnableLines.All(line => claimedQuantities.GetValueOrDefault(line.LineId) >= line.Quantity);
    }
}
