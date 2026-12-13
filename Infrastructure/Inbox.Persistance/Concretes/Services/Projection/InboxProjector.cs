using System;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Inbox.Persistance.Concretes.Services.Projection;

/// <summary>
/// Kaynak kaydı kendi scope'unda okuyup yazar: çağıran isteğin bağlamındaki kayıtlar işe karışmaz. Aynı kayıt aynı anda iki
/// yerden (ekran ve kuyruk) işlenirse ikincisi tekil anahtara takılır; bir kez yeniden denenir.
/// </summary>
public sealed class InboxProjector(IServiceScopeFactory scopeFactory) : IInboxProjector
{
    private const int MaxAttempts = 3;

    /// <inheritdoc />
    public async Task<InboxProjectionResult?> ProjectAsync(string sourceCode, Guid sourceId, CancellationToken cancellationToken = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<InboxConversationWriter>().WriteAsync(sourceCode, sourceId, cancellationToken);
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                // Diğer işleyici aynı kaydı az önce yazdı; güncel hâliyle yeniden denenir.
            }
        }
    }
}
