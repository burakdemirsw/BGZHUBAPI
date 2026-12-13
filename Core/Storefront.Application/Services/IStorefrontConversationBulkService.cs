using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>Sohbetler listesinde seçilen sohbetlerle yapılan toplu işlemler ve dışa aktarma.</summary>
public interface IStorefrontConversationBulkService
{
    /// <summary>Aynı işlemi seçilen sohbetlere tek tek uygular; uygulanamayan sohbet diğerlerini durdurmaz.</summary>
    Task<StorefrontBulkActionResponse> ExecuteAsync(Guid userId, StorefrontBulkActionRequest request, CancellationToken cancellationToken = default);

    /// <summary>Sohbetlerin müşteri ve yazışma bilgisi; okunmamış sayısını değiştirmez. Bulunamayan sohbet atlanır.</summary>
    Task<IReadOnlyList<StorefrontConversationDetailResponse>> ExportAsync(Guid userId, ExportStorefrontConversationsRequest request, CancellationToken cancellationToken = default);
}
