using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Notification;
using Application.DTOs.NotificationUser;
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
        private readonly INotificationUserRepository _notificationUserRepository;

        public NotificationService(
            INotificationRepository notificationRepository,
            INotificationUserRepository notificationUserRepository)
        {
            _notificationRepository = notificationRepository;
            _notificationUserRepository = notificationUserRepository;
        }

        // ══════════════════════════════════════════════════════════════════════
        // Notification CRUD
        // ══════════════════════════════════════════════════════════════════════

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

        public async Task<NotificationResponse> CreateAsync(CreateNotificationRequest request)
        {
            var notification = new Notification
            {
                Id = Guid.NewGuid(),
                NotificationTypeId = request.NotificationTypeId,
                Title = request.Title,
                Message = request.Message,
                IsBlocked = false,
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

            notification.Title = request.Title;
            notification.Message = request.Message;
            notification.IsBlocked = request.IsBlocked;
            notification.UpdatedDate = DateTime.UtcNow;

            _notificationRepository.Update(notification);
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

        // ══════════════════════════════════════════════════════════════════════
        // NotificationUser İşlemleri
        // ══════════════════════════════════════════════════════════════════════

        public async Task<List<NotificationUserResponse>> GetByUserIdAsync(Guid userId)
        {
            var notificationUsers = await _notificationUserRepository
                .GetWhere(nu => nu.UserId == userId, tracking: false)
                .Include(nu => nu.Notification)
                .OrderByDescending(nu => nu.CreatedDate)
                .ToListAsync();

            return notificationUsers.Select(nu => MapToNotificationUserResponse(nu)).ToList();
        }

        public async Task<List<NotificationUserResponse>> GetUnreadByUserIdAsync(Guid userId)
        {

            try
            {
                var notificationUsers = await _notificationUserRepository
              .GetWhere(nu => nu.UserId == userId && !nu.IsRead && !nu.IsBlocked, tracking: false)
              .Include(nu => nu.Notification)
              .OrderByDescending(nu => nu.CreatedDate)
              .ToListAsync();

                return notificationUsers.Select(nu => MapToNotificationUserResponse(nu)).ToList();
            }
            catch (Exception e)
            {
                Console.WriteLine(e.Message);

                throw;
            }
        }

        public async Task<int> GetUnreadCountByUserIdAsync(Guid userId)
        {
            var count = await _notificationUserRepository
                .GetWhere(nu => nu.UserId == userId && !nu.IsRead && !nu.IsBlocked, tracking: false)
                .CountAsync();

            return count;
        }

        public async Task SendNotificationToUsersAsync(SendNotificationRequest request)
        {
            var notification = await _notificationRepository.GetByIdAsync(request.NotificationId);
            if (notification is null)
                throw AppErrors.NotificationNotFound;

            foreach (var userId in request.UserIds)
            {
                var notificationUser = new NotificationUser
                {
                    Id = Guid.NewGuid(),
                    NotificationId = request.NotificationId,
                    UserId = userId,
                    IsRead = false,
                    ReadDate = null,
                    SentDate = DateTime.UtcNow,
                    IsBlocked = false,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };

                await _notificationUserRepository.AddAsync(notificationUser);
            }

            await _notificationUserRepository.SaveChangesAsync();
        }

        public async Task MarkAsReadAsync(Guid notificationUserId)
        {
            var notificationUser = await _notificationUserRepository.GetByIdAsync(notificationUserId);
            if (notificationUser is null)
                throw AppErrors.NotificationNotFound;

            notificationUser.IsRead = true;
            notificationUser.ReadDate = DateTime.UtcNow;
            notificationUser.UpdatedDate = DateTime.UtcNow;

            _notificationUserRepository.Update(notificationUser);
            await _notificationUserRepository.SaveChangesAsync();
        }

        public async Task MarkAllAsReadByUserIdAsync(Guid userId)
        {
            var notificationUsers = await _notificationUserRepository
                .GetWhere(nu => nu.UserId == userId && !nu.IsRead, tracking: true)
                .ToListAsync();

            foreach (var notificationUser in notificationUsers)
            {
                notificationUser.IsRead = true;
                notificationUser.ReadDate = DateTime.UtcNow;
                notificationUser.UpdatedDate = DateTime.UtcNow;
                _notificationUserRepository.Update(notificationUser);
            }

            await _notificationUserRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════
        // Mapping
        // ══════════════════════════════════════════════════════════════════════

        private static NotificationResponse MapToResponse(Notification n)
        {
            return new NotificationResponse(
                n.Id,
                n.NotificationTypeId,
                n.Title,
                n.Message,
                n.IsBlocked,
                n.CreatedDate,
                n.UpdatedDate);
        }

        private static NotificationUserResponse MapToNotificationUserResponse(NotificationUser nu)
        {
            return new NotificationUserResponse(
                nu.Id,
                nu.NotificationId,
                nu.UserId,
                nu.IsRead,
                nu.ReadDate,
                nu.SentDate,
                nu.IsBlocked,
                nu.CreatedDate,
                nu.UpdatedDate,
                nu.Notification?.Title ?? string.Empty,
                nu.Notification?.Message ?? string.Empty);
        }
    }
}
