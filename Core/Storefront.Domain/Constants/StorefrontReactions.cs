using System.Collections.Generic;

namespace Storefront.Domain.Constants;

/// <summary>
/// Mesaja bırakılabilen emojiler; panel ve widget aynı listeyi gösterir. Başka değer kabul edilmez: tepki alanından serbest
/// metin yazılamaz.
/// </summary>
public static class StorefrontReactions
{
    public static readonly IReadOnlyList<string> All = ["👍", "❤️", "😂", "😮", "😢", "🙏"];
}
