using System;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;

namespace Inbox.Application.Services;

/// <summary>Sohbetler listesinde seçilen konuşmalarla (sosyal medya mesajları) yapılan toplu işlemler.</summary>
public interface IInboxBulkService
{
    /// <summary>
    /// Aynı işlemi seçilen konuşmalara tek tek uygular (IInboxService.ChangeStateAsync: yetki ve kanalın desteği ona göre);
    /// uygulanamayan konuşma diğerlerini durdurmaz.
    /// </summary>
    Task<InboxBulkActionResponse> ExecuteAsync(Guid userId, InboxBulkActionRequest request, CancellationToken cancellationToken = default);
}
