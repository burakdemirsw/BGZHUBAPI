using System.Collections.Generic;
using System.Linq;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Şirketin Sipariş Takip &amp; İade'de kullandığı e-ticaret siteleri. Seçim hiç yapılmadıysa şirkette etkin
/// bütün siteler kullanılır; boş seçim hiçbirinin kullanılmadığı anlamına gelir.
/// </summary>
public sealed class OrderTrackingSiteSelection
{
    /// <summary>Seçim yapılmamış: şirkette etkin bütün siteler kullanılır.</summary>
    public static readonly OrderTrackingSiteSelection All = new(null);

    private readonly HashSet<string>? _codes;

    private OrderTrackingSiteSelection(HashSet<string>? codes)
    {
        _codes = codes;
    }

    /// <summary>Şirket seçim yapmadı; site bazında denetim gerekmez.</summary>
    public bool IsAll => _codes is null;

    /// <summary>Virgülle ayrılmış extension kodlarından (<c>ticimax,ikas</c>) seçim üretir.</summary>
    public static OrderTrackingSiteSelection FromCodes(string? codes) =>
        new((codes ?? string.Empty)
            .Split(',')
            .Select(OrderTrackingProviderCodes.Normalize)
            .Where(code => code.Length > 0)
            .ToHashSet());

    /// <summary>Extension kodu (<c>ExtensionDefinitions.Code</c>, yazımı farklı olabilir) seçimde mi.</summary>
    public bool Includes(string? extensionCode) =>
        _codes is null || _codes.Contains(OrderTrackingProviderCodes.Normalize(extensionCode));
}
