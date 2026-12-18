using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class AiChatSourceService(IEnumerable<IAiChatSourceProvider> providers) : IAiChatSourceService
{
    /// <inheritdoc />
    public async Task<AiChatSourceCustomer?> FindCustomerAsync(Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default)
        => FindProvider(source.AppCode) is { } provider
            ? await provider.FindCustomerAsync(companyId, source.RecordId, cancellationToken)
            : null;

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
        Guid companyId, IReadOnlyCollection<AiChatSourceRequest> sources, CancellationToken cancellationToken = default)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var appSources in sources.GroupBy(source => source.AppCode, StringComparer.OrdinalIgnoreCase))
        {
            if (FindProvider(appSources.Key) is not { } provider)
                continue;

            var recordIds = appSources.Select(source => source.RecordId).Distinct().ToList();
            foreach (var (recordId, name) in await provider.GetCustomerNamesAsync(companyId, recordIds, cancellationToken))
                names[recordId] = name;
        }

        return names;
    }

    private IAiChatSourceProvider? FindProvider(string? appCode)
        => providers.FirstOrDefault(provider => string.Equals(provider.AppCode, appCode, StringComparison.OrdinalIgnoreCase));
}
