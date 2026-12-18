using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI mesaj kayıtlarının servis arayüzü.
    /// </summary>
    public interface IAiService
    {
        /// <summary>Konuşmanın mesajları; konuşmanın kullanıcının şirketine ait olduğunu çağıran doğrular.</summary>
        Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId);
    }
}
