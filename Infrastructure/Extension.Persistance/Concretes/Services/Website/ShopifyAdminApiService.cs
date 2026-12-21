using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Persistance.Concretes.Services.Website.GraphQl;
using Extension.Persistance.Concretes.Services.Website.Mcp;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services.Website;

/// <inheritdoc />
public sealed partial class ShopifyAdminApiService(
    IShopifyService shopifyService,
    IMarketplaceCredentialProvider credentialProvider,
    IMemoryCache cache) : IShopifyAdminApiService
{
    private const string ProviderCode = "shopify";
    private const string QueryRoot = "queryType";
    private const string MutationRoot = "mutationType";
    private const int MaxTypeNames = 15;
    private const int TypeBatchSize = 20;

    // İşlemin şeması: girdi tipleri sonuna kadar, çıktı tipleri dönen tipten iki seviye okunur; çok büyük şema bu sayıda kesilir.
    private const int MaxSchemaTypes = 80;
    private const int MaxOutputDepth = 2;

    // İşlem listesi ve şema mağazanın API sürümüne göre değişir; Shopify yeni sürümü üç ayda bir çıkarır.
    private static readonly TimeSpan CatalogCacheDuration = TimeSpan.FromHours(6);

    private static readonly HashSet<string> BuiltInScalars = new(StringComparer.Ordinal) { "String", "Int", "Float", "Boolean", "ID" };

    /// <summary>
    /// Sohbetten çalıştırılmayan değişiklikler: uygulamanın aboneliği / kaldırılması, erişim anahtarları, webhook'lar (bizim
    /// kayıtlarımızı bozar), toplu işlemler, personel, ödeme hesabı ve kayıtlı kartlar.
    /// </summary>
    private static readonly string[] BlockedMutationPrefixes =
    [
        "appSubscription", "appPurchase", "appUsage", "appUninstall", "appRevokeAccessScopes", "delegateAccessToken",
        "storefrontAccessToken", "bulkOperation", "staffMember", "shopifyPayments", "customerPaymentMethod"
    ];

    private static readonly JsonElement EmptyObject = JsonSerializer.SerializeToElement(new { });

    // ── Introspection cevabı ──

    private sealed record TypeRef(string? Kind, string? Name, TypeRef? OfType);

    private sealed record ArgNode(string Name, string? Description, string? DefaultValue, TypeRef Type);

    private sealed record FieldNode(string Name, string? Description, List<ArgNode>? Args, TypeRef Type);

    private sealed record NameNode(string Name);

    private sealed record TypeNode(
        string Kind, string Name, string? Description, List<FieldNode>? Fields, List<ArgNode>? InputFields, List<NameNode>? EnumValues, List<NameNode>? PossibleTypes);

    private sealed record SchemaData([property: JsonPropertyName("__schema")] Dictionary<string, RootNode?>? Schema);

    private sealed record RootNode(List<FieldNode>? Fields);

    /// <summary>Önbellekteki tip; Shopify'da olmayan ad da (null) saklanır, her soruda yeniden sorulmasın.</summary>
    private sealed record CachedType(TypeNode? Type);

    private sealed record Operation(FieldNode Field, bool IsMutation);

    // ══════════════════════════════════════════════════════════════
    // İşlemler ve şema
    // ══════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<IReadOnlyList<ShopifyAdminApiOperation>> GetOperationsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var scope = await GetCacheScopeAsync(companyId, cancellationToken);
        var queries = await GetRootFieldsAsync(companyId, scope, QueryRoot, cancellationToken);
        var mutations = await GetRootFieldsAsync(companyId, scope, MutationRoot, cancellationToken);

        return
        [
            .. queries.Select(field => new ShopifyAdminApiOperation(field.Name, "query", FirstSentence(field.Description))),
            .. mutations.Where(field => !IsBlockedMutation(field.Name))
                .Select(field => new ShopifyAdminApiOperation(field.Name, "mutation", FirstSentence(field.Description)))
        ];
    }

    /// <inheritdoc />
    public async Task<string> GetSchemaAsync(
        Guid companyId, string operationName, IReadOnlyCollection<string>? typeNames = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(operationName))
            throw AppErrors.ShopifyInvalidRequest("operationName zorunludur; adı shopify_get_api_operations listesinden al.");

        var scope = await GetCacheScopeAsync(companyId, cancellationToken);
        var requested = CleanTypeNames(typeNames);
        if (requested.Count > 0)
        {
            var found = await GetTypesAsync(companyId, scope, requested, cancellationToken);
            return GraphQlSchemaText.Build(string.Join('\n', found.Values.Select(Render)), requested);
        }

        var operation = await FindOperationAsync(companyId, scope, operationName.Trim(), cancellationToken)
            ?? throw AppErrors.ShopifyInvalidRequest($"{operationName.Trim()} adında Shopify işlemi yok; adı shopify_get_api_operations listesinden al.");
        if (operation.IsMutation && IsBlockedMutation(operation.Field.Name))
            throw AppErrors.ShopifyInvalidRequest($"{operation.Field.Name} sohbetten çalıştırılamaz.");

        var definitions = await CollectTypesAsync(companyId, scope, operation.Field, cancellationToken);
        return GraphQlSchemaText.Build(RenderSignature(operation) + "\n" + string.Join('\n', definitions.Select(Render)));
    }

    private async Task<Operation?> FindOperationAsync(Guid companyId, string scope, string name, CancellationToken cancellationToken)
    {
        if ((await GetRootFieldsAsync(companyId, scope, QueryRoot, cancellationToken)).FirstOrDefault(field => field.Name == name) is { } query)
            return new Operation(query, false);

        return (await GetRootFieldsAsync(companyId, scope, MutationRoot, cancellationToken)).FirstOrDefault(field => field.Name == name) is { } mutation
            ? new Operation(mutation, true)
            : null;
    }

    /// <summary>
    /// İşlemin kullandığı tipler genişliğine okunur: girdi tipleri sonuna kadar (eksik alanla istek kurulamaz), çıktı tipleri dönen
    /// tipten <see cref="MaxOutputDepth"/> seviye. Kalanını model <c>typeNames</c> ile ister.
    /// </summary>
    private async Task<List<TypeNode>> CollectTypesAsync(Guid companyId, string scope, FieldNode field, CancellationToken cancellationToken)
    {
        var collected = new List<TypeNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var pending = new List<(string Name, bool IsInput, int Depth)>();

        void Enqueue(TypeRef? type, bool isInput, int depth)
        {
            if (NamedType(type) is { } name && !BuiltInScalars.Contains(name) && seen.Add(name))
                pending.Add((name, isInput, depth));
        }

        foreach (var argument in field.Args ?? [])
            Enqueue(argument.Type, true, 0);
        Enqueue(field.Type, false, 0);

        while (pending.Count > 0 && collected.Count < MaxSchemaTypes)
        {
            var batch = pending.Take(Math.Min(TypeBatchSize, MaxSchemaTypes - collected.Count)).ToList();
            pending.RemoveRange(0, batch.Count);

            var types = await GetTypesAsync(companyId, scope, batch.Select(item => item.Name).ToList(), cancellationToken);
            foreach (var (name, isInput, depth) in batch)
            {
                if (!types.TryGetValue(name, out var type))
                    continue;

                collected.Add(type);
                switch (type.Kind)
                {
                    case "INPUT_OBJECT":
                        foreach (var inputField in type.InputFields ?? [])
                            Enqueue(inputField.Type, true, depth);
                        break;

                    case "OBJECT" or "INTERFACE" when !isInput && depth < MaxOutputDepth:
                        foreach (var outputField in type.Fields ?? [])
                            Enqueue(outputField.Type, false, depth + 1);
                        break;

                    case "UNION" when depth < MaxOutputDepth:
                        foreach (var possible in type.PossibleTypes ?? [])
                            Enqueue(new TypeRef("OBJECT", possible.Name, null), false, depth + 1);
                        break;
                }
            }
        }

        return collected;
    }

    private async Task<List<FieldNode>> GetRootFieldsAsync(Guid companyId, string scope, string root, CancellationToken cancellationToken)
    {
        var cacheKey = $"shopify-admin-api:{scope}:{root}";
        if (cache.TryGetValue(cacheKey, out List<FieldNode>? cached) && cached is not null)
            return cached;

        var data = await shopifyService.RunAsync<SchemaData>(companyId, ShopifyChatQueries.RootFields(root), null, false, cancellationToken);
        var fields = data.Schema?.GetValueOrDefault(root)?.Fields
            ?? throw AppErrors.ShopifyInvalidRequest("Shopify işlem listesini vermedi; mağaza şema okumaya (introspection) izin vermiyor olabilir.");

        return cache.Set(cacheKey, fields.OrderBy(field => field.Name, StringComparer.Ordinal).ToList(), CatalogCacheDuration);
    }

    /// <summary>Adı verilen tipler; Shopify'da olmayan ad sonuçta yoktur.</summary>
    private async Task<Dictionary<string, TypeNode>> GetTypesAsync(
        Guid companyId, string scope, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, TypeNode>(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (var name in names.Distinct(StringComparer.Ordinal))
        {
            if (cache.TryGetValue(TypeCacheKey(scope, name), out CachedType? cached) && cached is not null)
            {
                if (cached.Type is not null)
                    result[name] = cached.Type;
            }
            else
            {
                missing.Add(name);
            }
        }

        foreach (var batch in missing.Chunk(TypeBatchSize))
        {
            var data = await shopifyService.RunAsync<Dictionary<string, TypeNode?>>(
                companyId, ShopifyChatQueries.Types(batch), null, false, cancellationToken);
            for (var index = 0; index < batch.Length; index++)
            {
                var type = data.GetValueOrDefault($"t{index}");
                cache.Set(TypeCacheKey(scope, batch[index]), new CachedType(type), CatalogCacheDuration);
                if (type is not null)
                    result[batch[index]] = type;
            }
        }

        return result;
    }

    private static string TypeCacheKey(string scope, string name) => $"shopify-admin-api:{scope}:type:{name}";

    /// <summary>Önbellek mağaza ve API sürümü başınadır; bağlantı bilgisi olmayan şirket ortak önbellekten liste görmesin.</summary>
    private async Task<string> GetCacheScopeAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        return $"{credentials.Require("shop").Trim().ToLowerInvariant()}:{credentials.Require("api_version").Trim()}";
    }

    // ══════════════════════════════════════════════════════════════
    // Sorgu ve değişiklik
    // ══════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<JsonElement> QueryAsync(Guid companyId, ShopifyAdminApiRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var query = RequireQuery(request);
        if (IsChange(query))
            throw AppErrors.ShopifyInvalidRequest("Bu araç yalnız okur; değişiklik (mutation) için shopify_run_api_change kullan.");

        return await shopifyService.RunAsync(companyId, query, ReadVariables(request.Variables), false, cancellationToken) ?? EmptyObject;
    }

    /// <inheritdoc />
    public async Task<JsonElement> ExecuteChangeAsync(Guid companyId, ShopifyAdminApiRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (FindChangeError(request) is { } error)
            throw AppErrors.ShopifyInvalidRequest(error);

        // Sınıra takılan istek Shopify'da çalışmadan reddedilir; yalnız o durumda yeniden gönderilir (ShopifyGraphQlRunner).
        return await shopifyService.RunAsync(companyId, request.Query!, ReadVariables(request.Variables), true, cancellationToken) ?? EmptyObject;
    }

    /// <inheritdoc />
    public string? FindChangeError(ShopifyAdminApiRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        try
        {
            var query = RequireQuery(request);
            if (!IsChange(query))
                return "Bu araç yalnız değişiklik (mutation) çalıştırır; okumak için shopify_get_api_data kullan.";

            if (RootFieldNames(query).FirstOrDefault(IsBlockedMutation) is { } blocked)
                return $"{blocked} sohbetten çalıştırılamaz (uygulamanın aboneliği ve erişimi, webhook, toplu işlem, personel, ödeme hesabı ve "
                    + "kayıtlı kartlar Shopify panelinden yönetilir).";

            ReadVariables(request.Variables);
            return null;
        }
        catch (AppException ex)
        {
            return ex.Message;
        }
    }

    private static string RequireQuery(ShopifyAdminApiRequest request)
        => string.IsNullOrWhiteSpace(request.Query) ? throw AppErrors.ShopifyInvalidRequest("query zorunludur.") : request.Query;

    private static bool IsChange(string query) => GraphQlOperationGuard.ResolveToolType(query) == ExtensionToolTypes.Write;

    private static bool IsBlockedMutation(string name)
        => name.Contains("WebhookSubscription", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("webhookSubscription", StringComparison.OrdinalIgnoreCase)
            || BlockedMutationPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Değişkenler JSON nesnesi ya da onun metni olarak gelir; yoksa null.</summary>
    private static JsonObject? ReadVariables(JsonElement? variables)
    {
        if (variables is not { } element || element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;

        var isText = element.ValueKind == JsonValueKind.String;
        if (isText && string.IsNullOrWhiteSpace(element.GetString()))
            return null;

        try
        {
            return JsonNode.Parse(isText ? element.GetString()! : element.GetRawText()) as JsonObject
                ?? throw AppErrors.ShopifyInvalidRequest("variables bir JSON nesnesi olmalıdır, ör. {\"id\":\"gid://shopify/Product/1\"}.");
        }
        catch (JsonException)
        {
            throw AppErrors.ShopifyInvalidRequest("variables geçerli bir JSON nesnesi olmalıdır.");
        }
    }

    /// <summary>
    /// Belgenin kök seçimindeki alan adları (takma adlar atlanır). Yalnız engelli işlemi bulmak içindir: süslü parantez derinliği 1
    /// olan, argüman ya da yönerge (@) içinde olmayan adlar.
    /// </summary>
    internal static List<string> RootFieldNames(string document)
    {
        var names = new List<string>();
        int braces = 0, parens = 0;
        for (var i = 0; i < document.Length;)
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

            switch (c)
            {
                case '{': braces++; i++; continue;
                case '}': braces--; i++; continue;
                case '(': parens++; i++; continue;
                case ')': parens--; i++; continue;
            }

            if (!(char.IsLetter(c) || c == '_'))
            {
                i++;
                continue;
            }

            var start = i;
            while (i < document.Length && (char.IsLetterOrDigit(document[i]) || document[i] == '_'))
                i++;

            if (braces != 1 || parens != 0 || (start > 0 && document[start - 1] is '@' or '$'))
                continue;

            // "takmaAd: alan" ise ad, iki noktadan sonraki kelimedir; o kelime de bu döngüde okunur.
            var next = i;
            while (next < document.Length && char.IsWhiteSpace(document[next]))
                next++;
            if (next < document.Length && document[next] == ':')
                continue;

            names.Add(document[start..i]);
        }

        return names;
    }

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

    // ══════════════════════════════════════════════════════════════
    // Şemayı metne (SDL) çevirme; kısaltmayı GraphQlSchemaText yapar
    // ══════════════════════════════════════════════════════════════

    private static string RenderSignature(Operation operation)
    {
        var field = operation.Field;
        var builder = new StringBuilder(operation.IsMutation
            ? "# Değişiklik (mutation): shopify_run_api_change ile çalıştır.\n"
            : "# Okuma (query): shopify_get_api_data ile çalıştır.\n");
        AppendDescription(builder, field.Description, string.Empty);
        builder.Append(operation.IsMutation ? "mutation " : "query ").Append(field.Name);

        if (field.Args is { Count: > 0 } args)
        {
            builder.Append("(\n");
            foreach (var argument in args)
            {
                AppendDescription(builder, argument.Description, "  ");
                builder.Append("  ").Append(argument.Name).Append(": ").Append(RenderType(argument.Type));
                if (!string.IsNullOrWhiteSpace(argument.DefaultValue))
                    builder.Append(" = ").Append(argument.DefaultValue);
                builder.Append('\n');
            }

            builder.Append(')');
        }

        return builder.Append(": ").Append(RenderType(field.Type)).ToString();
    }

    private static string Render(TypeNode type)
    {
        var builder = new StringBuilder();
        switch (type.Kind)
        {
            case "SCALAR":
                builder.Append("scalar ").Append(type.Name).Append('\n');
                AppendDescription(builder, type.Description, "  ");
                return builder.ToString().TrimEnd();

            case "UNION":
                return $"union {type.Name} = {string.Join(" | ", (type.PossibleTypes ?? []).Select(possible => possible.Name))}";

            case "ENUM":
                builder.Append("enum ").Append(type.Name).Append(" {\n");
                AppendDescription(builder, type.Description, "  ");
                foreach (var value in type.EnumValues ?? [])
                    builder.Append("  ").Append(value.Name).Append('\n');
                return builder.Append('}').ToString();

            case "INPUT_OBJECT":
                builder.Append("input ").Append(type.Name).Append(" {\n");
                AppendDescription(builder, type.Description, "  ");
                foreach (var inputField in type.InputFields ?? [])
                {
                    AppendDescription(builder, inputField.Description, "  ");
                    builder.Append("  ").Append(inputField.Name).Append(": ").Append(RenderType(inputField.Type));
                    if (!string.IsNullOrWhiteSpace(inputField.DefaultValue))
                        builder.Append(" = ").Append(inputField.DefaultValue);
                    builder.Append('\n');
                }

                return builder.Append('}').ToString();

            default:
                // Çıktı tiplerinde alan açıklaması yazılmaz: şemanın boyu sınırlıdır, alan adları çoğu zaman yeter.
                builder.Append(type.Kind == "INTERFACE" ? "interface " : "type ").Append(type.Name).Append(" {\n");
                AppendDescription(builder, type.Description, "  ");
                foreach (var field in type.Fields ?? [])
                {
                    builder.Append("  ").Append(field.Name);
                    if (field.Args is { Count: > 0 } args)
                        builder.Append('(').Append(string.Join(", ", args.Select(argument => $"{argument.Name}: {RenderType(argument.Type)}"))).Append(')');
                    builder.Append(": ").Append(RenderType(field.Type)).Append('\n');
                }

                return builder.Append('}').ToString();
        }
    }

    /// <summary>Açıklama """…""" bloğu olarak yazılır; GraphQlSchemaText onu kısaltıp yorum satırına çevirir.</summary>
    private static void AppendDescription(StringBuilder builder, string? description, string indent)
    {
        if (!string.IsNullOrWhiteSpace(description))
            builder.Append(indent).Append("\"\"\"").Append(description.Replace("\"\"\"", "\"", StringComparison.Ordinal)).Append("\"\"\"\n");
    }

    private static string RenderType(TypeRef? type) => type?.Kind switch
    {
        "NON_NULL" => RenderType(type.OfType) + "!",
        "LIST" => "[" + RenderType(type.OfType) + "]",
        _ => type?.Name ?? "?"
    };

    private static string? NamedType(TypeRef? type) => type?.Kind is "NON_NULL" or "LIST" ? NamedType(type.OfType) : type?.Name;

    private static List<string> CleanTypeNames(IReadOnlyCollection<string>? typeNames)
        => (typeNames ?? [])
            .Select(name => name?.Trim().TrimEnd('!').Trim('[', ']', '!') ?? string.Empty)
            .Where(name => TypeNamePattern().IsMatch(name))
            .Distinct(StringComparer.Ordinal)
            .Take(MaxTypeNames)
            .ToList();

    private static string? FirstSentence(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return null;

        var text = string.Join(' ', description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var end = text.IndexOf(". ", StringComparison.Ordinal);
        return (end > 0 ? text[..end] : text).TrimEnd('.');
    }

    [GeneratedRegex(@"^[_A-Za-z]\w*$")]
    private static partial Regex TypeNamePattern();
}
