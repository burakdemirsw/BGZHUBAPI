using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services
{
    /// <summary>
    /// Müşteri kaydına bağlı eski AI sohbetleri: AI'a müşteriyi tanıtır, listede müşterinin adını verir. Yeni bağlı sohbet
    /// açılmaz (Sohbetler'deki AI paneli kaldırıldı); var olanlar AI Sohbet listesinde yalnız okunur.
    /// </summary>
    public interface IAiChatSourceService
    {
        /// <summary>Kaydın müşterisi; kayıt silindiyse ya da uygulaması tanınmıyorsa <c>null</c>.</summary>
        Task<AiChatSourceCustomer?> FindCustomerAsync(Guid companyId, AiChatSourceRequest source, CancellationToken cancellationToken = default);

        /// <summary>Sohbetlerin bağlı olduğu kayıtların müşteri adı (kayıt → ad).</summary>
        Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(Guid companyId, IReadOnlyCollection<AiChatSourceRequest> sources, CancellationToken cancellationToken = default);
    }
}
