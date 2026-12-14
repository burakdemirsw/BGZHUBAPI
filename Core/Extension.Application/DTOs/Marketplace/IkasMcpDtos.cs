using System.Collections.Generic;
using System.Text.Json;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>İkas MCP sunucusunun açtığı bir yönetim işlemi (siparişleri listele, iade yap …).</summary>
/// <param name="Name">GraphQL alanının adı (listOrder, refundOrderLine).</param>
/// <param name="Type">query: yalnız okur, mutation: mağazada kayıt değiştirir.</param>
public sealed record IkasMcpOperation(string Name, string Description, string Category, string Type);

/// <summary>İkas MCP sunucusunda çalıştırılacak GraphQL belgesi.</summary>
/// <param name="Query">Adı olan tek işlem, ör. <c>query orders($o: DateFilterInput) { listOrder(orderedAt: $o) { count } }</c>.</param>
/// <param name="Variables">
/// Değişkenler: nesne ya da nesnenin JSON metni. İkas tarihleri milisaniye ister; "date:2026-12-14" gibi yazılan Türkiye saati
/// gönderilirken çevrilir.
/// </param>
public sealed record IkasMcpRequest(string? Query = null, JsonElement? Variables = null);

/// <summary>Okunan kayıtların sohbet ekranındaki tablosunun bir kolonu.</summary>
/// <param name="Title">Türkçe başlık.</param>
/// <param name="Path">Kayıttaki alanın yolu, ör. <c>customer.fullName</c>.</param>
public sealed record IkasMcpColumn(string? Title = null, string? Path = null);

/// <summary>Sohbet ekranında gösterilecek satırlar.</summary>
/// <param name="TotalCount">Süzgece uyan bütün kayıtlar; İkas bildirmediyse null.</param>
public sealed record IkasMcpTable(List<Dictionary<string, string?>> Rows, int? TotalCount);
