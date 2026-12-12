using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;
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

        public Task<PagedResult<AiMessageResponse>> GetPagedMessagesAsync(PaginationRequest request)
        {
            return _aiMessageService.GetPagedAsync(request);
        }

        public Task<AiMessageResponse> GetMessageByIdAsync(Guid id)
        {
            return _aiMessageService.GetByIdAsync(id);
        }

        public Task<List<AiMessageResponse>> GetMessagesByConversationIdAsync(Guid conversationId)
        {
            return _aiMessageService.GetByConversationIdAsync(conversationId);
        }

        public Task<AiMessageResponse> CreateMessageAsync(CreateAiMessageRequest request)
        {
            return _aiMessageService.CreateAsync(request);
        }

        public Task UpdateMessageAsync(Guid id, UpdateAiMessageRequest request)
        {
            return _aiMessageService.UpdateAsync(id, request);
        }

        public Task DeleteMessageAsync(Guid id)
        {
            return _aiMessageService.DeleteAsync(id);
        }
    }
}
