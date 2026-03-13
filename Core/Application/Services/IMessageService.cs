using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Message;

namespace Application.Services
{
    /// <summary>
    /// Message CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface IMessageService
    {
        Task<List<MessageResponse>> GetAllAsync();
        Task<MessageResponse> GetByIdAsync(Guid id);
        Task<List<MessageResponse>> GetByApplicationIdAsync(Guid IntegrationId);
        Task<List<MessageResponse>> GetByAssignedUserIdAsync(Guid assignedUserId);
        Task<List<MessageResponse>> GetByFromIdAsync(string fromId);
        Task<List<MessageResponse>> GetUnreadMessagesByFromIdAsync(string fromId);
        Task<MessageResponse> CreateAsync(CreateMessageRequest request);
        Task UpdateAsync(Guid id, UpdateMessageRequest request);
        Task DeleteAsync(Guid id);
        Task MarkAsReadAsync(Guid id);
    }
}
