using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services
{
    public class AiService : IAiService
    {
        private readonly IAiMessageService _aiMessageService;

        public AiService(
            IAiMessageService aiMessageService)
        {
            _aiMessageService = aiMessageService;
        }

        public Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId)
        {
            return _aiMessageService.GetByConversationIdAsync(conversationId);
        }
    }
}
