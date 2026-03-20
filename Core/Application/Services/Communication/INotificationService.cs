using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Notification;
using Application.DTOs.NotificationUser;

namespace Application.Services
{
    /// <summary>
    /// Bildirim CRUD işlemleri için servis arayüzü.
    /// </summary>
    public interface INotificationService
    {
        Task<PagedResult<NotificationResponse>> GetPagedAsync(PaginationRequest request);
        Task<NotificationResponse> GetByIdAsync(Guid id);
        Task<NotificationResponse> CreateAsync(CreateNotificationRequest request);
        Task UpdateAsync(Guid id, UpdateNotificationRequest request);
        Task DeleteAsync(Guid id);

        // NotificationUser işlemleri
        Task<List<NotificationUserResponse>> GetByUserIdAsync(Guid userId);
        Task<List<NotificationUserResponse>> GetUnreadByUserIdAsync(Guid userId);
        Task<int> GetUnreadCountByUserIdAsync(Guid userId);
        Task SendNotificationToUsersAsync(SendNotificationRequest request);
        Task MarkAsReadAsync(Guid notificationUserId);
        Task MarkAllAsReadByUserIdAsync(Guid userId);
    }
}
