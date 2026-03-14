using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Notification;

namespace Application.Services
{
    /// <summary>
    /// Bildirim CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface INotificationService
    {
        Task<List<NotificationResponse>> GetAllAsync();
        Task<NotificationResponse> GetByIdAsync(Guid id);
        Task<List<NotificationResponse>> GetByUserIdAsync(Guid userId);
        Task<List<NotificationResponse>> GetUnreadByUserIdAsync(Guid userId);
        Task<int> GetUnreadCountByUserIdAsync(Guid userId);
        Task<NotificationResponse> CreateAsync(CreateNotificationRequest request);
        Task UpdateAsync(Guid id, UpdateNotificationRequest request);
        Task MarkAsReadAsync(Guid id);
        Task MarkAllAsReadByUserIdAsync(Guid userId);
        Task DeleteAsync(Guid id);
    }
}
