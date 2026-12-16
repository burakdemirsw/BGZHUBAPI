namespace Extension.Application.DTOs.Marketplace;

/// <summary>ikas mağazasında kayıtlı bildirim adresi (listWebhook / saveWebhook); kapsam başına bir kayıt.</summary>
/// <param name="Id">ikas'taki kaydın numarası.</param>
/// <param name="Scope">Bildirim türü, ör. <c>store/order/created</c>.</param>
/// <param name="Endpoint">ikas'ın bildirimi gönderdiği adres.</param>
public sealed record IkasWebhook(string Id, string Scope, string Endpoint);
