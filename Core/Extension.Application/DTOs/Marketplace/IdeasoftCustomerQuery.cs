namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ideasoft müşteri select sorgu parametreleri. CustomerId verilirse tekil kayıt (/admin-api/customers/{id}) çekilir;
/// aksi halde liste endpoint'i sayfalı çağrılır ve verilen filtreler query string olarak iletilir.
/// </summary>
public sealed record IdeasoftCustomerQuery(
    int? CustomerId = null,
    string? Email = null,
    string? Phone = null,
    string? Search = null,
    int Page = 1,
    int Limit = 100);
