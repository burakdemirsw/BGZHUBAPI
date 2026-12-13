using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services
{
    /// <summary>
    /// Müşteri kaydının yanında AI'ya soru sorulabilen uygulama (ör. Sohbetler ekranı). Uygulama müşterisini kendi katmanında
    /// tanıtır ve DI'a eklenir; AI Sohbet'te uygulamaya özel kod yazılmaz.
    /// </summary>
    public interface IAiChatSourceProvider
    {
        /// <summary>Kaydın uygulaması (<c>AppCodes</c>).</summary>
        string AppCode { get; }

        /// <summary>Kaydın ekranı; bu menüyü göremeyen kullanıcı kaydın AI sohbetini açamaz.</summary>
        string MenuUrl { get; }

        /// <summary>Kaydın müşterisi; kayıt bu şirkette yoksa <c>null</c>.</summary>
        Task<AiChatSourceCustomer?> FindCustomerAsync(Guid companyId, Guid recordId, CancellationToken cancellationToken = default);

        /// <summary>Kayıtların müşteri adı, adı bilinmeyende telefonu (kayıt → ad); ikisi de yoksa kayıt dönmez.</summary>
        Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(Guid companyId, IReadOnlyCollection<Guid> recordIds, CancellationToken cancellationToken = default);
    }
}
