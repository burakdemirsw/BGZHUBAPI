using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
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

        public async Task<PagedResult<NotificationResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _notificationRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(n =>
                    n.Title.ToLower().Contains(searchTerm) ||
                    (n.Message != null && n.Message.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "title" => request.SortDescending ? query.OrderByDescending(n => n.Title) : query.OrderBy(n => n.Title),
                "createddate" => request.SortDescending ? query.OrderByDescending(n => n.CreatedDate) : query.OrderBy(n => n.CreatedDate),
                _ => query.OrderByDescending(n => n.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(n => MapToResponse(n))
                .ToListAsync();

            return PagedResult<NotificationResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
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
            // Notifications tablosundaki TÜM bildirimleri al
            // LEFT JOIN ile NotificationUsers tablosuna bağlan
            // Sadece kullanıcının okumadığı veya hiç görmediği bildirimleri getir
            var query = from notification in _notificationRepository
                            .GetWhere(n => !n.IsBlocked, tracking: false)
                            .Include(n => n.NotificationType)
                        join notificationUser in _notificationUserRepository.GetAll(tracking: false)
                            on new { NotificationId = notification.Id, UserId = userId }
                            equals new { notificationUser.NotificationId, notificationUser.UserId }
                            into notificationUserGroup
                        from nu in notificationUserGroup.DefaultIfEmpty()
                        where nu == null || (!nu.IsRead && !nu.IsBlocked)
                        orderby notification.CreatedDate descending
                        select new
                        {
                            Notification = notification,
                            NotificationUser = nu
                        };

            var results = await query.ToListAsync();

            return results.Select(r => new NotificationUserResponse(
                r.NotificationUser?.Id ?? Guid.Empty,
                r.Notification.Id,
                userId,
                r.NotificationUser?.IsRead ?? false,
                r.NotificationUser?.ReadDate,
                r.NotificationUser?.SentDate,
                r.NotificationUser?.IsBlocked ?? false,
                r.NotificationUser?.CreatedDate ?? r.Notification.CreatedDate,
                r.NotificationUser?.UpdatedDate ?? r.Notification.UpdatedDate,
                r.Notification.Title,
                r.Notification.Message
            )).ToList();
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
