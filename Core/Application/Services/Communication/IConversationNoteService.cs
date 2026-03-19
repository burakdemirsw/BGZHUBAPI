using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.ConversationNote;

namespace Application.Services
{
    public interface IConversationNoteService
    {
        Task<List<ConversationNoteResponse>> GetAllAsync();
        Task<ConversationNoteResponse> GetByIdAsync(Guid id);
        Task<List<ConversationNoteResponse>> GetByConversationIdAsync(Guid conversationId);
        Task<List<ConversationNoteResponse>> GetByUserIdAsync(Guid userId);
        Task<ConversationNoteResponse> CreateAsync(CreateConversationNoteRequest request);
        Task UpdateAsync(Guid id, UpdateConversationNoteRequest request);
        Task DeleteAsync(Guid id);
    }
}
