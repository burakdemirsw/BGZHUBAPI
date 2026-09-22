using System.Text.Json;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// GraphQL tabanlı sağlayıcıya (İkas, Shopify) ham sorgu isteği. Yanıtın <c>data</c> bölümü olduğu gibi döner.
/// Mağaza verisini değiştiren <c>mutation</c> yalnızca <see cref="AllowMutation"/> açıkça true verilirse çalışır.
/// </summary>
public sealed record GraphQlQueryRequest(
    string Query,
    JsonElement? Variables = null,
    bool AllowMutation = false);
