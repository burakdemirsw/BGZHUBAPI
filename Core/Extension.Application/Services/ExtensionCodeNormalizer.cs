using System.Globalization;
using System.Text;

namespace Extension.Application.Services;

/// <summary>
/// <c>ExtensionDefinitions.Code</c> serbest yazılır ("İkas", "Sürat Kargo", "dhl kargo"); kod tarafındaki sabitlerle
/// karşılaştırmadan önce aksan, boşluk ve büyük / küçük harf farkları temizlenir.
/// </summary>
public static class ExtensionCodeNormalizer
{
    /// <summary>Yalnız harf ve rakam bırakır, aksanları atar, küçük harfe çevirir ("İkas" → "ikas").</summary>
    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;

        var decomposed = code.Trim().TrimStart('@').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(character))
                builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }
}
