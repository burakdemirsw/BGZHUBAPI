#nullable enable
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>GraphQL isteğini değişkenleriyle çalıştırıp cevabın <c>data</c> bölümünü modele çevirir. Boş cevap hatadır.</summary>
internal static class GraphQlDataExtensions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Task<T> QueryAsync<T>(this IIkasService service, Guid companyId, string query, object variables, CancellationToken cancellationToken)
        where T : class
        => ReadAsync<T>("İkas", service.ExecuteGraphQlAsync(companyId, ToRequest(query, variables, allowMutation: false), cancellationToken));

    public static Task<T> MutateAsync<T>(this IIkasService service, Guid companyId, string mutation, object variables, CancellationToken cancellationToken)
        where T : class
        => ReadAsync<T>("İkas", service.ExecuteGraphQlAsync(companyId, ToRequest(mutation, variables, allowMutation: true), cancellationToken));

    public static Task<T> QueryAsync<T>(this IShopifyService service, Guid companyId, string query, object variables, CancellationToken cancellationToken)
        where T : class
        => ReadAsync<T>("Shopify", service.ExecuteGraphQlAsync(companyId, ToRequest(query, variables, allowMutation: false), cancellationToken));

    public static Task<T> MutateAsync<T>(this IShopifyService service, Guid companyId, string mutation, object variables, CancellationToken cancellationToken)
        where T : class
        => ReadAsync<T>("Shopify", service.ExecuteGraphQlAsync(companyId, ToRequest(mutation, variables, allowMutation: true), cancellationToken));

    private static GraphQlQueryRequest ToRequest(string query, object variables, bool allowMutation)
        => new(query, JsonSerializer.SerializeToElement(variables, Json), allowMutation);

    private static async Task<T> ReadAsync<T>(string providerName, Task<JsonElement?> response)
        where T : class
        => (await response)?.Deserialize<T>(Json) ?? throw new InvalidOperationException($"{providerName} boş cevap döndü.");
}
