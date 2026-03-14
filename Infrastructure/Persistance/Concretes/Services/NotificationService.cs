using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Notification;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Bildirim CRUD işlemlerini yürüten servis.
    /// </summary>
    public class NotificationService : INotificationService
    {
        private readonly INotificationRepository _notificationRepository;

        public NotificationService(INotificationRepository notificationRepository)
        {
            _notificationRepository = notificationRepository;
        }

        public async Task<List<NotificationResponse>> GetAllAsync()
        {
            var notifications = await _notificationRepository.GetAll(tracking: false).ToListAsync();
            return notifications.Select(n => MapToResponse(n)).ToList();
        }

        public async Task<NotificationResponse> GetByIdAsync(Guid id)
        {
            var notification = await _notificationRepository.GetByIdAsync(id);
            if (notification is null)
                throw AppErrors.NotificationNotFound;

            return MapToResponse(notification);
        }

        public async Task<List<NotificationResponse>> GetByUserIdAsync(Guid userId)
        {
            var notifications = await _notificationRepository
                .GetWhere(n => n.UserId == userId, tracking: false)
                .OrderByDescending(n => n.CreatedDate)
                .ToListAsync();

            return notifications.Select(n => MapToResponse(n)).ToList();
        }

        public async Task<List<NotificationResponse>> GetUnreadByUserIdAsync(Guid userId)
        {
            var notifications = await _notificationRepository
                .GetWhere(n => n.UserId == userId && !n.IsRead && !n.IsBlocked, tracking: false)
                .OrderByDescending(n => n.CreatedDate)
                .ToListAsync();

            return notifications.Select(n => MapToResponse(n)).ToList();
        }

        public async Task<int> GetUnreadCountByUserIdAsync(Guid userId)
        {
            var count = await _notificationRepository
                .GetWhere(n => n.UserId == userId && !n.IsRead && !n.IsBlocked, tracking: false)
                .CountAsync();

            return count;
        }

        public async Task<NotificationResponse> CreateAsync(CreateNotificationRequest request)
        {
            var notification = new Notification
            {
                Id = Guid.NewGuid(),
                NotificationTypeId = request.NotificationTypeId,
                UserId = request.UserId,
                Title = request.Title,
                Message = request.Message,
                IsRead = false,
                IsBlocked = false,
                SentDate = DateTime.UtcNow,
                ReadDate = null,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _notificationRepository.AddAsync(notification);
            await _notificationRepository.SaveChangesAsync();

            return MapToResponse(notification);
        }

        public async Task UpdateAsync(Guid id, UpdateNotificationRequest request)
        {
            var notification = await _notificationRepository.GetByIdAsync(id);
            if (notification is null)
                throw AppErrors.NotificationNotFound;

            notification.IsRead = request.IsRead;
            notification.IsBlocked = request.IsBlocked;
            notification.UpdatedDate = DateTime.UtcNow;

            if (request.IsRead && notification.ReadDate is null)
            {
                notification.ReadDate = DateTime.UtcNow;
            }

            _notificationRepository.Update(notification);
            await _notificationRepository.SaveChangesAsync();
        }

        public async Task MarkAsReadAsync(Guid id)
        {
            var notification = await _notificationRepository.GetByIdAsync(id);
            if (notification is null)
                throw AppErrors.NotificationNotFound;

            notification.IsRead = true;
            notification.ReadDate = DateTime.UtcNow;
            notification.UpdatedDate = DateTime.UtcNow;

            _notificationRepository.Update(notification);
            await _notificationRepository.SaveChangesAsync();
        }

        public async Task MarkAllAsReadByUserIdAsync(Guid userId)
        {
            var notifications = await _notificationRepository
                .GetWhere(n => n.UserId == userId && !n.IsRead, tracking: true)
                .ToListAsync();

            foreach (var notification in notifications)
            {
                notification.IsRead = true;
                notification.ReadDate = DateTime.UtcNow;
                notification.UpdatedDate = DateTime.UtcNow;
                _notificationRepository.Update(notification);
            }

            await _notificationRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var notification = await _notificationRepository.GetByIdAsync(id);
            if (notification is null)
                throw AppErrors.NotificationNotFound;

            _notificationRepository.Remove(notification);
            await _notificationRepository.SaveChangesAsync();
        }

        private static NotificationResponse MapToResponse(Notification n)
        {
            return new NotificationResponse(
                n.Id,
                n.NotificationTypeId,
                n.UserId,
                n.Title,
                n.Message,
                n.IsRead,
                n.IsBlocked,
                n.SentDate,
                n.ReadDate,
                n.CreatedDate,
                n.UpdatedDate);
        }
    }
}
