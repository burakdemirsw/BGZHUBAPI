using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Chat;
using Application.DTOs.Common;
using Application.DTOs.Customer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ConversationService : IConversationService
    {
        private readonly IConversationRepository _conversationRepository;
        private readonly IRepository<UserIntegrationUserSocialMediaAccount> _userIntSmaRepository;
        private readonly IMessageRepository _messageRepository;
        private readonly IConversationTagRepository _conversationTagRepository;
        private readonly IConversationNoteRepository _conversationNoteRepository;

        public ConversationService(
            IConversationRepository conversationRepository,
            IRepository<UserIntegrationUserSocialMediaAccount> userIntSmaRepository,
            IMessageRepository messageRepository,
            IConversationTagRepository conversationTagRepository,
            IConversationNoteRepository conversationNoteRepository)
        {
            _conversationRepository = conversationRepository;
            _userIntSmaRepository = userIntSmaRepository;
            _messageRepository = messageRepository;
            _conversationTagRepository = conversationTagRepository;
            _conversationNoteRepository = conversationNoteRepository;
        }

        public async Task<PagedResult<ConversationResponse>> GetPagedAsync(PaginationRequest request)
        {
            var query = _conversationRepository.GetAll(tracking: false).AsQueryable();

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "createddate" => request.SortDescending ? query.OrderByDescending(c => c.CreatedDate) : query.OrderBy(c => c.CreatedDate),
                "updateddate" => request.SortDescending ? query.OrderByDescending(c => c.UpdatedDate) : query.OrderBy(c => c.UpdatedDate),
                _ => query.OrderByDescending(c => c.UpdatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(c => MapToResponse(c))
                .ToListAsync();

            return PagedResult<ConversationResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ConversationResponse> GetByIdAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            return MapToResponse(conversation);
        }

        public async Task<List<ConversationResponse>> GetByUserIntSmaIdAsync(Guid userIntSmaId)
        {
            var items = await _conversationRepository
                .GetWhere(c => c.UserIntegrationUserSocialMediaAccountId == userIntSmaId, tracking: false)
                .OrderByDescending(c => c.LastMessageDate ?? c.UpdatedDate)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationResponse> CreateAsync(CreateConversationRequest request)
        {
            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                UserIntegrationUserSocialMediaAccountId = request.UserIntegrationUserSocialMediaAccountId,
                CustomerId = request.CustomerId,
                CompanyId = request.CompanyId,
                IsFavorite = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                IsEscalateToHuman = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();

            return MapToResponse(conversation);
        }

        public async Task UpdateAsync(Guid id, UpdateConversationRequest request)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.UserIntegrationUserSocialMediaAccountId = request.UserIntegrationUserSocialMediaAccountId;
            conversation.CustomerId = request.CustomerId;
            conversation.CompanyId = request.CompanyId;
            conversation.LastMessageDate = request.LastMessageDate;
            conversation.IsFavorite = request.IsFavorite;
            conversation.IsBlocked = request.IsBlocked;
            conversation.IsArchived = request.IsArchived;
            conversation.IsLocked = request.IsLocked;
            conversation.IsEscalateToHuman = request.IsEscalateToHuman;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            _conversationRepository.Remove(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task ArchiveAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsArchived = true;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnarchiveAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsArchived = false;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task BlockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsBlocked = true;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnblockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsBlocked = false;
            conversation.UpdatedDate = DateTime.UtcNow;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // CHAT UI METODLARİ
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Kullanıcının sidebar için conversation tip sayılarını getirir.
        /// </summary>
        public async Task<ConversationSidebarResponse> GetSidebarCountsAsync(Guid userId)
        {
            var userIntSmaIds = await GetUserIntSmaIdsAsync(userId);

            if (userIntSmaIds.Count == 0)
            {
                return new ConversationSidebarResponse([
                    new ConversationTypeSidebarItem("messages", "Gelen Mesajlar", 0),
                    new ConversationTypeSidebarItem("archived-messages", "Arşivlenenler", 0),
                    new ConversationTypeSidebarItem("locked-messages", "Kilitlenenler", 0)
                ]);
            }

            var conversations = await _conversationRepository
                .GetWhere(c => c.UserIntegrationUserSocialMediaAccountId != null && userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId.Value), tracking: false)
                .ToListAsync();

            var messagesCount = conversations.Count(c => !c.IsArchived && !c.IsLocked);
            var archivedCount = conversations.Count(c => c.IsArchived);
            var lockedCount = conversations.Count(c => c.IsLocked);

            return new ConversationSidebarResponse([
                new ConversationTypeSidebarItem("messages", "Gelen Mesajlar", messagesCount),
                new ConversationTypeSidebarItem("archived-messages", "Arşivlenenler", archivedCount),
                new ConversationTypeSidebarItem("locked-messages", "Kilitlenenler", lockedCount)
            ]);
        }

        /// <summary>
        /// Kullanıcının sohbet listesini getirir.
        /// </summary>
        public async Task<ConversationListResponse> GetUserConversationsAsync(Guid userId, GetConversationsRequest request)
        {
            var userIntSmaIds = await GetUserIntSmaIdsAsync(userId);

            if (userIntSmaIds.Count == 0)
            {
                return new ConversationListResponse([], 0);
            }

            var query = _conversationRepository
                .GetWhere(c => c.UserIntegrationUserSocialMediaAccountId != null && userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId.Value), tracking: false)
                .Include(c => c.Customer)
                .Include(c => c.Messages!.OrderByDescending(m => m.CreatedDate).Take(1))
                .Include(c => c.UserIntegrationUserSocialMediaAccount)
                    .ThenInclude(u => u.UserSocialMediaAccount)
                        .ThenInclude(us => us.SocialMediaAccount)
                .Include(c => c.UserIntegrationUserSocialMediaAccount)
                    .ThenInclude(u => u.IntegrationUser)
                        .ThenInclude(iu => iu.Integration)
                .AsQueryable();

            // Tip filtreleme
            query = request.Type switch
            {
                "archived-messages" => query.Where(c => c.IsArchived),
                "locked-messages" => query.Where(c => c.IsLocked),
                _ => query.Where(c => !c.IsArchived && !c.IsLocked) // messages (default)
            };

            // Arama
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLower();
                query = query.Where(c =>
                    c.Customer != null && (
                        c.Customer.PlatformName.ToLower().Contains(searchTerm) ||
                        c.Customer.PlatformUsername.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            var conversations = await query
                .OrderByDescending(c => c.LastMessageDate ?? c.UpdatedDate)
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            // Conversation ID'lerini al
            var conversationIds = conversations.Select(c => c.Id).ToList();

            // Tags'leri toplu olarak çek
            var conversationTags = await _conversationTagRepository
                .GetWhere(ct => conversationIds.Contains(ct.ConversationId), tracking: false)
                .Include(ct => ct.Tag)
                .ToListAsync();

            // Notes'ları toplu olarak çek
            var conversationNotes = await _conversationNoteRepository
                .GetWhere(cn => conversationIds.Contains(cn.ConversationId), tracking: false)
                .ToListAsync();

            // Dictionary'lere dönüştür (hızlı erişim için)
            var tagsLookup = conversationTags
                .GroupBy(ct => ct.ConversationId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(ct => new ConversationTagItem(
                        ct.Tag.Id,
                        ct.Tag.Name,
                        ct.Tag.ColorCode)).ToList());

            var notesLookup = conversationNotes
                .GroupBy(cn => cn.ConversationId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(cn => new ConversationNoteItem(
                        cn.Id,
                        cn.NoteText,
                        cn.CreatedDate)).ToList());

            var headers = conversations.Select(c =>
            {
                var customerName = c.Customer?.PlatformName ?? c.Customer?.PlatformUsername ?? "Bilinmeyen";
                var lastMessage = c.Messages?.FirstOrDefault();
                var unreadCount = c.Messages?.Count(m => !m.IsRead) ?? 0;
                var socialMediaPhotoUrl = c.UserIntegrationUserSocialMediaAccount?.UserSocialMediaAccount?.SocialMediaAccount?.PhotoUrl;
                var integrationPhotoUrl = c.UserIntegrationUserSocialMediaAccount?.IntegrationUser?.Integration?.PhotoUrl;

                // Tags ve Notes'ları al
                var tags = tagsLookup.TryGetValue(c.Id, out var tagList) ? tagList : [];
                var notes = notesLookup.TryGetValue(c.Id, out var noteList) ? noteList : [];

                return new ConversationHeader(
                    Id: c.Id,
                    CustomerName: customerName,
                    CustomerInitials: GetInitials(customerName),
                    CustomerAvatarColor: GetAvatarColor(customerName),
                    SocialMediaPhotoUrl: socialMediaPhotoUrl,
                    IntegrationPhotoUrl: integrationPhotoUrl,
                    LastMessage: lastMessage?.MessageContent,
                    LastMessageId: c.LastMessageId,
                    LastMessageDate: c.LastMessageDate,
                    UnreadCount: unreadCount,
                    IsFavorite: c.IsFavorite,
                    IsBlocked: c.IsBlocked,
                    Tags: tags,
                    Notes: notes
                );
            }).ToList();

            return new ConversationListResponse(headers, totalCount);
        }

        /// <summary>
        /// Conversation'a ait mesajları getirir.
        /// </summary>
        public async Task<ConversationMessagesResponse> GetConversationMessagesAsync(Guid userId, Guid conversationId)
        {
            var userIntSmaIds = await GetUserIntSmaIdsAsync(userId);

            var conversation = await _conversationRepository
                .GetWhere(c => c.Id == conversationId && c.UserIntegrationUserSocialMediaAccountId != null && userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId.Value), tracking: false)
                .Include(c => c.Customer)
                .FirstOrDefaultAsync();

            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            var messages = await _messageRepository
                .GetWhere(m => m.ConversationId == conversationId, tracking: false)
                .OrderBy(m => m.CreatedDate)
                .ToListAsync();

            var chatMessages = messages.Select(m => new ChatMessage(
                Id: m.Id,
                ConversationId: conversationId,
                Text: m.MessageContent,
                ImageUrl: m.File,
                Source: m.Source,
                IsRead: m.IsRead,
                CreatedDate: m.CreatedDate
            )).ToList();

            var customerName = conversation.Customer?.PlatformName ?? conversation.Customer?.PlatformUsername ?? "Bilinmeyen";

            return new ConversationMessagesResponse(
                ConversationId: conversationId,
                CustomerName: customerName,
                CustomerPlatformUsername: conversation.Customer?.PlatformUsername,
                Messages: chatMessages,
                TotalCount: chatMessages.Count
            );
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // PRİVATE HELPER METHODS
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<List<Guid>> GetUserIntSmaIdsAsync(Guid userId)
        {
            return await _userIntSmaRepository
                .GetWhere(x => x.UserId == userId, tracking: false)
                .Select(x => x.Id)
                .ToListAsync();
        }

        private static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "?";

            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
                return parts[0][..Math.Min(2, parts[0].Length)].ToUpper();

            return $"{parts[0][0]}{parts[^1][0]}".ToUpper();
        }

        private static string GetAvatarColor(string name)
        {
            var colors = new[]
            {
                "#FF6B6B", "#4ECDC4", "#45B7D1", "#96CEB4", "#FFEAA7",
                "#DDA0DD", "#98D8C8", "#F7DC6F", "#BB8FCE", "#85C1E9"
            };

            var hash = name.GetHashCode();
            return colors[Math.Abs(hash) % colors.Length];
        }

        private static ConversationResponse MapToResponse(Conversation c)
        {
            var customerName = c.Customer != null
                ? c.Customer.PlatformName ?? c.Customer.PlatformUsername
                : null;

            return new ConversationResponse(
                c.Id,
                c.UserIntegrationUserSocialMediaAccountId,
                c.CustomerId,
                c.CompanyId,
                customerName,
                c.LastMessageDate,
                c.IsFavorite,
                c.IsBlocked,
                c.IsArchived,
                c.IsLocked,
                c.IsEscalateToHuman,
                c.CreatedDate,
                c.UpdatedDate);
        }
    }
}



