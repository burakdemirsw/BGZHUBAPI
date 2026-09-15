using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Application.DTOs.Chat;
using Application.DTOs.Common;
using Application.DTOs.Customer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Conversation servisi - sadele�tirilmi� iskelet implementasyon.
    /// Nebim odakl� yeni ak�� burada geni�letilecek.
    /// </summary>
    public class ConversationService : IConversationService
    {
        private readonly AIMessageDbContext _context;
        private readonly IConversationRepository _conversationRepository;

        public ConversationService(AIMessageDbContext context, IConversationRepository conversationRepository)
        {
            _context = context;
            _conversationRepository = conversationRepository;
        }

        // ---- CRUD ----

        public async Task<PagedResult<ConversationResponse>> GetPagedAsync(PaginationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var query = _context.Conversations
                .AsNoTracking()
                .Where(c => c.CompanyId == request.CompanyId);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(c => c.LastMessageDate ?? c.CreatedDate)
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(c => Map(c))
                .ToListAsync();

            return PagedResult<ConversationResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ConversationResponse> GetByIdAsync(Guid id)
        {
            var entity = await _context.Conversations.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id)
                ?? throw new InvalidOperationException($"Konu�ma bulunamad�: {id}");
            return Map(entity);
        }

        public Task<List<ConversationResponse>> GetByCompanyIdAsync(Guid companyId)
            => Task.FromResult(new List<ConversationResponse>());

        public async Task<ConversationResponse> CreateAsync(CreateConversationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var entity = new Conversation
            {
                CompanyId = request.CompanyId,
                ConversationTypeId = request.ConversationTypeId,
            };

            await _context.Conversations.AddAsync(entity);
            await _context.SaveChangesAsync();

            return Map(entity);
        }

        private static readonly DateTime SqlDateTimeMinValue = new(1753, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public async Task<Guid> CreateConversationAsync(Guid companyId, Guid userId, string firstName, string lastName)
        {
            var entity = new Conversation
            {
                CompanyId = companyId,
                ConversationTypeId = Guid.Parse("d4a13a08-777f-4f04-995b-5e57a46be8bb"),
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                IsFavorite =false,
                IsEscalateToHuman = false,
                LastMessageDate = DateTime.Now,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now,
                IsTest = false,
            };

            NormalizeSqlDateTimeValues(entity);

            await _context.Conversations.AddAsync(entity);
            await _context.SaveChangesAsync();

            return entity.Id;
        }

        private static void NormalizeSqlDateTimeValues(Conversation entity)
        {
            var properties = typeof(Conversation)
                .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Where(x => x.CanRead && x.CanWrite && x.PropertyType == typeof(DateTime));

            foreach (var property in properties)
            {
                var value = (DateTime)(property.GetValue(entity) ?? default(DateTime));

                if (value < SqlDateTimeMinValue)
                {
                    property.SetValue(entity, SqlDateTimeMinValue);
                }
            }
        }

        public async Task UpdateAsync(Guid id, UpdateConversationRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var entity = await _context.Conversations.FirstOrDefaultAsync(c => c.Id == id)
                ?? throw new InvalidOperationException($"Konu�ma bulunamad�: {id}");

            entity.CompanyId = request.CompanyId;
            entity.ConversationTypeId = request.ConversationTypeId;
            entity.LastMessageDate = request.LastMessageDate;
            entity.IsFavorite = request.IsFavorite;
            entity.IsBlocked = request.IsBlocked;
            entity.IsArchived = request.IsArchived;
            entity.IsLocked = request.IsLocked;
            entity.IsEscalateToHuman = request.IsEscalateToHuman;

            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _context.Conversations.FirstOrDefaultAsync(c => c.Id == id);
            if (entity is null) return;

            _context.Conversations.Remove(entity);
            await _context.SaveChangesAsync();
        }

        public Task ArchiveAsync(Guid id) => SetFlagAsync(id, c => c.IsArchived = true);
        public Task UnarchiveAsync(Guid id) => SetFlagAsync(id, c => c.IsArchived = false);
        public Task BlockAsync(Guid id) => SetFlagAsync(id, c => c.IsBlocked = true);
        public Task UnblockAsync(Guid id) => SetFlagAsync(id, c => c.IsBlocked = false);
        public Task FavoriteAsync(Guid id) => SetFlagAsync(id, c => c.IsFavorite = true);
        public Task UnfavoriteAsync(Guid id) => SetFlagAsync(id, c => c.IsFavorite = false);
        public Task LockAsync(Guid id) => SetFlagAsync(id, c => c.IsLocked = true);
        public Task UnlockAsync(Guid id) => SetFlagAsync(id, c => c.IsLocked = false);
        public Task EscalateToHumanAsync(Guid id) => SetFlagAsync(id, c => c.IsEscalateToHuman = true);
        public Task UnescalateToHumanAsync(Guid id) => SetFlagAsync(id, c => c.IsEscalateToHuman = false);

        // ---- Chat UI ----

        public Task<ConversationSidebarResponse> GetSidebarCountsAsync(Guid userId)
        {
            var items = new List<ConversationTypeSidebarItem>
            {
                new(ConversationFilterType.Messages, "Gelen Mesajlar", 0),
            };
            return Task.FromResult(new ConversationSidebarResponse(items));
        }

        public async Task<ConversationListResponse> GetUserConversationsAsync(Guid userId, GetConversationsRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var companyId = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync();

            if (!companyId.HasValue || companyId == Guid.Empty)
                return new ConversationListResponse(new List<ConversationHeader>(), 0);

            var query = _context.Conversations
                .AsNoTracking()
                .Where(c => c.CompanyId == companyId.Value);

            query = request.Type switch
            {
                ConversationFilterType.ArchivedMessages => query.Where(c => c.IsArchived),
                ConversationFilterType.LockedMessages => query.Where(c => c.IsLocked),
                ConversationFilterType.EscalatedMessages => query.Where(c => c.IsEscalateToHuman),
                ConversationFilterType.TestMessages => query.Where(c => c.IsTest),
                _ => query.Where(c => !c.IsArchived && !c.IsLocked && !c.IsEscalateToHuman && !c.IsTest)
            };

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.Trim().ToLowerInvariant();
                query = query.Where(c =>
                    c.Id.ToString().ToLower().Contains(searchTerm)
                    || _context.Messages.Any(m => m.ConversationId == c.Id
                        && m.MessageContent != null
                        && m.MessageContent.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();
            var page = request.Page < 1 ? 1 : request.Page;
            var pageSize = request.PageSize < 1 ? 50 : request.PageSize;

            var conversations = await query
                .OrderByDescending(c => c.LastMessageDate ?? c.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new
                {
                    c.Id,
                    c.LastMessageId,
                    c.LastMessageDate,
                    c.IsFavorite,
                    c.IsBlocked,
                    c.IsArchived,
                    c.IsEscalateToHuman,
                    c.IsTest,
                    UnreadCount = _context.Messages.Count(m => m.ConversationId == c.Id && !m.IsRead),
                    LastMessageText = _context.Messages
                        .Where(m => m.ConversationId == c.Id)
                        .OrderByDescending(m => m.CreatedDate)
                        .Select(m => m.MessageContent)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var items = conversations
                .Select(c => new ConversationHeader(
                    Id: c.Id,
                    CustomerName: c.IsTest ? "Test Conversation" : "Conversation",
                    CustomerInitials: c.IsTest ? "TC" : "CV",
                    CustomerAvatarColor: c.IsTest ? "#7C3AED" : "#2563EB",
                    LastMessage: c.LastMessageText,
                    LastMessageId: c.LastMessageId,
                    LastMessageDate: c.LastMessageDate,
                    UnreadCount: c.UnreadCount,
                    IsFavorite: c.IsFavorite,
                    IsBlocked: c.IsBlocked,
                    IsArchived: c.IsArchived,
                    IsEscalateToHuman: c.IsEscalateToHuman,
                    IsTest: c.IsTest))
                .ToList();

            return new ConversationListResponse(items, totalCount);
        }

        public async Task<ConversationMessagesResponse> GetConversationMessagesAsync(Guid userId, Guid conversationId)
        {
            var messageEntities = await _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.CreatedDate)
                .ToListAsync();

            var messages = messageEntities
                .Select(m =>
                {
                    var renderPayload = DeserializeRenderPayload(m.RenderPayloadJson);

                    return new ChatMessage(
                        m.Id,
                        m.ConversationId ?? Guid.Empty,
                        m.MessageContent,
                        m.File,
                        m.Source,
                        m.IsRead,
                        m.CreatedDate,
                        renderPayload?.ResponseType,
                        renderPayload?.Blocks,
                        renderPayload?.ToolPayloads,
                        renderPayload?.HasImage ?? false,
                        renderPayload?.ImageUrl,
                        renderPayload?.HasExcel ?? false,
                        renderPayload?.ExcelUrl,
                        m.IsLiked);
                })
                .ToList();

            return new ConversationMessagesResponse(
                ConversationId: conversationId,
                CustomerDetail: null,
                Messages: messages,
                Tags: new List<ConversationTagItem>(),
                Notes: new List<ConversationNoteItem>(),
                Orders: new List<ConversationOrderSummary>(),
                TotalCount: messages.Count);
        }

        public async Task SetMessageReactionAsync(Guid userId, Guid conversationId, Guid messageId, bool? isLiked, string? reason = null, string? description = null)
        {
            var affectedRows = await _context.Messages
                .Where(m => m.Id == messageId && m.ConversationId == conversationId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(m => m.IsLiked, isLiked)
                    .SetProperty(m => m.UpdatedDate, DateTime.Now));

            if (affectedRows == 0)
                throw new InvalidOperationException($"Mesaj bulunamadı: {messageId}");

            if (isLiked.HasValue && !string.IsNullOrWhiteSpace(reason))
            {
                var reactionReason = new Domain.Entities.MessageReactionReason
                {
                    Id = Guid.NewGuid(),
                    MessageId = messageId,
                    UserId = userId,
                    IsLiked = isLiked.Value,
                    Reason = reason.Trim(),
                    Description = description?.Trim(),
                    CreatedDate = DateTime.Now,
                    UpdatedDate = DateTime.Now
                };

                await _context.MessageReactionReasons.AddAsync(reactionReason);
                await _context.SaveChangesAsync();
            }
        }

        // ---- Helpers ----

        private async Task SetFlagAsync(Guid id, Action<Conversation> apply)
        {
            var entity = await _context.Conversations.FirstOrDefaultAsync(c => c.Id == id)
                ?? throw new InvalidOperationException($"Konu�ma bulunamad�: {id}");

            apply(entity);
            await _context.SaveChangesAsync();
        }

        private static AiChatRenderPayload? DeserializeRenderPayload(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            try
            {
                return JsonSerializer.Deserialize<AiChatRenderPayload>(value, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static ConversationResponse Map(Conversation c) => new(
            Id: c.Id,
            CompanyId: c.CompanyId,
            ConversationTypeId: c.ConversationTypeId,
            CustomerName: null,
            LastMessageDate: c.LastMessageDate,
            IsFavorite: c.IsFavorite,
            IsBlocked: c.IsBlocked,
            IsArchived: c.IsArchived,
            IsLocked: c.IsLocked,
            IsEscalateToHuman: c.IsEscalateToHuman,
            IsTest: c.IsTest,
            CreatedDate: c.CreatedDate,
            UpdatedDate: c.UpdatedDate);
    }
}
