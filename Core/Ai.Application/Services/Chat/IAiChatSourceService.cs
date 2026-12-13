using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services
{
    /// <summary>
    /// Müşteri kaydına bağlı AI sohbeti: kayıt başına tek sohbet açar, AI'a müşteriyi tanıtır. Kaydın uygulamasını görebilen
    /// kullanıcıya açıktır (menü + lisans); tanınmayan uygulama, yetkisiz ya da başka şirketin kaydı bulunamadı sayılır
    /// (<c>AppErrors.AiChatSourceNotFound</c>).
    /// </summary>
    public interface IAiChatSourceService
    {
        /// <summary>Kaydın AI sohbeti; bu kayıtta henüz soru sorulmadıysa <c>null</c>.</summary>
        Task<Guid?> FindConversationIdAsync(Guid userId, Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default);

        /// <summary>Kaydın AI sohbetini açar; varsa onu döner.</summary>
        Task<Guid> OpenConversationAsync(Guid userId, Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default);

        /// <summary>Kaydın müşterisi; kayıt silindiyse ya da uygulaması tanınmıyorsa <c>null</c>.</summary>
        Task<AiChatSourceCustomer?> FindCustomerAsync(Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default);

        /// <summary>Sohbetlerin bağlı olduğu kayıtların müşteri adı (kayıt → ad).</summary>
        Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(Guid companyId, IReadOnlyCollection<AiChatSourceRequest> sources, CancellationToken cancellationToken = default);
    }
}
