using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website;

/// <summary>
/// ikas bildirim (webhook) adresleri: https://builders.ikas.com/docs/admin-api/webhooks. Kayıt bağlantının uygulamasına (client_id)
/// aittir; kapsam başına bir adres tutulur. ikas adrese 200 dışında cevap alırsa 3 kez yeniden dener, sonra bırakır.
/// </summary>
public partial class IkasService
{
    private const string ListWebhooksQuery = """
        query {
          listWebhook { id scope endpoint deleted }
        }
        """;

    // saveWebhook yalnız Admin API v1'dedir (v2'de saveWebhooks); bağlantılar varsayılan olarak v1 kullanır.
    private const string SaveWebhookMutation = """
        mutation ($input: WebhookInput!) {
          saveWebhook(input: $input) { id scope endpoint deleted }
        }
        """;

    /// <inheritdoc />
    public Task<List<IkasWebhook>> ListWebhooksAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ExecuteWithLogContextAsync(companyId, "ikas_list_webhooks", async () =>
        {
            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasListWebhookData>>(companyId, ListWebhooksQuery, cancellationToken: cancellationToken);
            return ToWebhooks(response?.Data?.ListWebhook ?? throw new InvalidOperationException("ikas bildirim adresleri okunamadı."));
        });

    /// <inheritdoc />
    public Task<List<IkasWebhook>> SaveWebhookAsync(Guid companyId, IReadOnlyCollection<string> scopes, string endpoint, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        if (scopes.Count == 0)
            throw new ArgumentException("En az bir kapsam verilmelidir.", nameof(scopes));

        return ExecuteWithLogContextAsync(companyId, "ikas_save_webhook", async () =>
        {
            var input = new { scopes = scopes.ToList(), endpoint = endpoint.Trim() };
            var response = await RunGraphQlQueryAsync<IkasGraphQlResponse<IkasSaveWebhookData>>(
                companyId, SaveWebhookMutation, new { input }, cancellationToken);
            return ToWebhooks(response?.Data?.SaveWebhook ?? throw new InvalidOperationException("ikas bildirim adresini kaydetmedi."));
        });
    }

    private static List<IkasWebhook> ToWebhooks(List<IkasWebhookItem> items)
        => items
            .Where(w => w.Deleted != true && !string.IsNullOrWhiteSpace(w.Scope))
            .Select(w => new IkasWebhook(w.Id ?? string.Empty, w.Scope!, w.Endpoint ?? string.Empty))
            .ToList();

    private sealed record IkasListWebhookData(List<IkasWebhookItem>? ListWebhook);

    private sealed record IkasSaveWebhookData(List<IkasWebhookItem>? SaveWebhook);

    private sealed record IkasWebhookItem(string? Id, string? Scope, string? Endpoint, bool? Deleted);
}
