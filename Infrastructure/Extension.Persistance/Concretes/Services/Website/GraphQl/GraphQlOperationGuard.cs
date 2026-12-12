using System;
using Extension.Application.DTOs.Marketplace;
using Extension.Domain.Entities;
using Domain.Exceptions;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>
/// Ham GraphQL isteğini sağlayıcıya gitmeden doğrular: sorgu boş olamaz, mağaza verisini değiştiren
/// <c>mutation</c> / <c>subscription</c> yalnızca istekte açıkça izin verilirse geçer.
/// </summary>
internal static class GraphQlOperationGuard
{
    public static void Validate(GraphQlQueryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
            throw AppErrors.ExtensionGraphQlQueryRequired;

        if (!request.AllowMutation && ContainsWriteOperation(request.Query))
            throw AppErrors.ExtensionGraphQlMutationNotAllowed;
    }

    /// <summary>Belgenin işlem tipi: mağaza verisini değiştiren operasyon varsa yazma, yoksa okuma.</summary>
    public static string ResolveToolType(string document)
        => ContainsWriteOperation(document) ? ExtensionToolTypes.Write : ExtensionToolTypes.Read;

    /// <summary>
    /// Belgedeki üst seviye (süslü parantez dışındaki) operasyon anahtar kelimelerine bakar; alan adları,
    /// string'ler ve yorumlar içindeki "mutation" kelimesi sayılmaz.
    /// </summary>
    private static bool ContainsWriteOperation(string document)
    {
        var depth = 0;
        var i = 0;
        while (i < document.Length)
        {
            var c = document[i];

            if (c == '#')
            {
                while (i < document.Length && document[i] != '\n')
                    i++;
                continue;
            }

            if (c == '"')
            {
                i = SkipString(document, i);
                continue;
            }

            if (c is '{' or '(')
                depth++;
            else if (c is '}' or ')')
                depth--;
            else if (depth == 0 && (char.IsLetter(c) || c == '_'))
            {
                var start = i;
                while (i < document.Length && (char.IsLetterOrDigit(document[i]) || document[i] == '_'))
                    i++;

                var word = document[start..i];
                if (word is "mutation" or "subscription")
                    return true;
                continue;
            }

            i++;
        }

        return false;
    }

    // "..." ve """...""" (block string) atlanır; kaçış karakteri yalnızca normal string'de geçerlidir.
    private static int SkipString(string document, int index)
    {
        if (string.CompareOrdinal(document, index, "\"\"\"", 0, 3) == 0)
        {
            var end = document.IndexOf("\"\"\"", index + 3, StringComparison.Ordinal);
            return end < 0 ? document.Length : end + 3;
        }

        var i = index + 1;
        while (i < document.Length && document[i] != '"')
            i += document[i] == '\\' ? 2 : 1;

        return i + 1;
    }
}
