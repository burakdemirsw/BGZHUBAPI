using System.Text;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>
/// Sipariş kaynağının karşılaştırma anahtarı. Site aynı kaynağı farklı yazabiliyor ("TicimaxWeb", "Ticimax Web",
/// "NativeIOS", "NativeiOS"); anahtar yalnız harf ve rakamlardan oluşur, küçük harfli ve Türkçe karaktersizdir.
/// dbo.OrderSmsProviderChannels.ChannelKey bu biçimde yazılır.
/// </summary>
internal static class OrderSmsChannelKey
{
    /// <summary>Siparişte kaynak yazmıyorsa.</summary>
    public const string Unspecified = "unspecified";

    /// <summary>dbo.OrderSmsChannelSettings ve dbo.OrderSmsMessages ChannelKey / ChannelName uzunluğu.</summary>
    public const int MaxLength = 100;

    public static string Normalize(string? channelName)
    {
        if (string.IsNullOrWhiteSpace(channelName))
            return Unspecified;

        var builder = new StringBuilder(channelName.Length);
        foreach (var character in channelName)
        {
            if (char.IsLetterOrDigit(character))
                builder.Append(Fold(character));
        }

        if (builder.Length == 0)
            return Unspecified;

        return builder.Length <= MaxLength ? builder.ToString() : builder.ToString(0, MaxLength);
    }

    private static char Fold(char character) => character switch
    {
        'İ' or 'I' or 'ı' => 'i',
        'Ş' or 'ş' => 's',
        'Ç' or 'ç' => 'c',
        'Ğ' or 'ğ' => 'g',
        'Ö' or 'ö' => 'o',
        'Ü' or 'ü' => 'u',
        _ => char.ToLowerInvariant(character),
    };
}
