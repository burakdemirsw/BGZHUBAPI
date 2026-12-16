using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Ai.Application.DTOs.Chat;
using Application.DTOs.Common;
using Application.DTOs.Customer;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;
using IAiCreditService = Application.Services.IAiCreditService;
using ICompanyAccessService = Application.Services.ICompanyAccessService;

namespace Ai.Persistance.Concretes.Services.Communication
{
    /// <summary>
    /// Conversation servisi - sadele�tirilmi� iskelet implementasyon.
    /// Nebim odakl� yeni ak�� burada geni�letilecek.
    /// </summary>
    public class ConversationService : IConversationService
    {
        /// <summary>Aramada büyük / küçük harf ve aksan farkı sayılmaz</summary>
        private const string SearchCollation = "Latin1_General_100_CI_AI";
        private const string UserSource = nameof(AiMessageSource.user);
        private const int FirstMessageMaxLength = 200;
        private const int TitleMaxLength = 100;
        private const int MaxSearchedSources = 500;

        private readonly AIMessageDbContext _context;
        private readonly IConversationRepository _conversationRepository;
        private readonly IAiCreditService _aiCreditService;
        private readonly ICompanyAccessService _companyAccessService;
        private readonly IAiChatSourceService _sourceService;
        private readonly IAiChatConcurrencyLimiter _concurrencyLimiter;
        private readonly IAiChatRunTracker _runTracker;
        private readonly IAiChatAttachmentService _attachmentService;

        public ConversationService(
            AIMessageDbContext context,
            IConversationRepository conversationRepository,
            IAiCreditService aiCreditService,
            ICompanyAccessService companyAccessService,
            IAiChatSourceService sourceService,
            IAiChatConcurrencyLimiter concurrencyLimiter,
            IAiChatRunTracker runTracker,
            IAiChatAttachmentService attachmentService)
        {
            _context = context;
            _conversationRepository = conversationRepository;
            _aiCreditService = aiCreditService;
            _companyAccessService = companyAccessService;
            _sourceService = sourceService;
            _concurrencyLimiter = concurrencyLimiter;
            _runTracker = runTracker;
            _attachmentService = attachmentService;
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
            var entity = AiConversationFactory.Create(companyId);

            NormalizeSqlDateTimeValues(entity);

            await _context.Conversations.AddAsync(entity);
            await _context.SaveChangesAsync();

            return entity.Id;
        }

        /// <inheritdoc />
        public async Task<Guid> GetUserCompanyIdAsync(Guid userId)
        {
            var companyId = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.CompanyId)
                .FirstOrDefaultAsync();

            return companyId is { } id && id != Guid.Empty
                ? id
                : throw AppErrors.CompanyAccessDenied;
        }

        /// <inheritdoc />
        public async Task<Guid> GetAccessibleConversationCompanyIdAsync(Guid userId, Guid conversationId)
        {
            var companyId = await GetUserCompanyIdAsync(userId);

            // Another company's conversation is reported as not found, so its existence is not leaked
            var isOwnConversation = await _context.Conversations
                .AsNoTracking()
                .AnyAsync(c => c.Id == conversationId && c.CompanyId == companyId);

            return isOwnConversation ? companyId : throw AppErrors.ConversationNotFound;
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

        /// <inheritdoc />
        public Task ArchiveAsync(Guid userId, Guid id) => SetArchivedAsync(userId, id, isArchived: true);

        /// <inheritdoc />
        public Task UnarchiveAsync(Guid userId, Guid id) => SetArchivedAsync(userId, id, isArchived: false);

        /// <inheritdoc />
        public async Task RenameAsync(Guid userId, Guid id, string? title)
        {
            var trimmed = title?.Trim();
            if (trimmed?.Length > TitleMaxLength)
                throw AppErrors.ConversationTitleTooLong(TitleMaxLength);

            await GetAccessibleConversationCompanyIdAsync(userId, id);

            var newTitle = string.IsNullOrEmpty(trimmed) ? null : trimmed;
            await _context.Conversations
                .Where(c => c.Id == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(c => c.Title, newTitle));
        }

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

            // Sabitleme ve bölüm kişiye özeldir; sabitlenen sohbet bölümünde ikinci kez listelenmez
            var userStates = _context.ConversationUserStates.AsNoTracking().Where(s => s.UserId == userId);
            query = request switch
            {
                { SectionId: { } sectionId } => query.Where(c =>
                    userStates.Any(s => s.ConversationId == c.Id && s.SectionId == sectionId && !s.IsPinned)),
                { Group: ConversationListGroup.Pinned } => query.Where(c => userStates.Any(s => s.ConversationId == c.Id && s.IsPinned)),
                { Group: ConversationListGroup.Ungrouped } => query.Where(c => !userStates.Any(s => s.ConversationId == c.Id)),
                _ => query
            };

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = FoldDotlessI(request.SearchTerm.Trim());
                var sourceRecordIds = await FindSourceRecordIdsAsync(companyId.Value, searchTerm);
                query = query.Where(c =>
                    c.Id.ToString().Contains(searchTerm)
                    || (c.Title != null
                        && EF.Functions.Collate(c.Title.Replace("ı", "i").Replace("İ", "i"), SearchCollation).Contains(searchTerm))
                    || (c.SourceRecordId != null && sourceRecordIds.Contains(c.SourceRecordId.Value))
                    || _context.Messages.Any(m => m.ConversationId == c.Id
                        && m.MessageContent != null
                        && EF.Functions.Collate(m.MessageContent.Replace("ı", "i").Replace("İ", "i"), SearchCollation).Contains(searchTerm)));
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
                    c.SourceAppCode,
                    c.SourceRecordId,
                    c.Title,
                    UserState = userStates
                        .Where(s => s.ConversationId == c.Id)
                        .Select(s => new { s.IsPinned, s.SectionId })
                        .FirstOrDefault(),
                    UnreadCount = _context.Messages.Count(m => m.ConversationId == c.Id && !m.IsRead),
                    LastMessageText = _context.Messages
                        .Where(m => m.ConversationId == c.Id)
                        .OrderByDescending(m => m.CreatedDate)
                        .Select(m => m.MessageContent)
                        .FirstOrDefault(),
                    FirstMessageText = _context.Messages
                        .Where(m => m.ConversationId == c.Id && m.Source == UserSource && m.MessageContent != null)
                        .OrderBy(m => m.CreatedDate)
                        .Select(m => m.MessageContent!.Substring(0, FirstMessageMaxLength))
                        .FirstOrDefault(),
                    // Kullanıcısız kaydedilmiş eski soruda soran, ilk cevabın kullanıcısıdır (bkz. ResolveAskers)
                    StartedByUserId = _context.Messages
                        .Where(m => m.ConversationId == c.Id && m.CreatedUserId != null)
                        .OrderBy(m => m.CreatedDate)
                        .Select(m => m.CreatedUserId)
                        .FirstOrDefault()
                })
                .ToListAsync();

            var starterNames = await GetUserNamesAsync(conversations.Select(c => c.StartedByUserId).OfType<Guid>());

            var sourceNames = await _sourceService.GetCustomerNamesAsync(
                companyId.Value,
                conversations
                    .Where(c => c.SourceAppCode is not null && c.SourceRecordId is not null)
                    .Select(c => new AiChatSourceRequest(c.SourceAppCode!, c.SourceRecordId!.Value))
                    .ToList());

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
                    IsTest: c.IsTest,
                    Source: ToSource(c.SourceAppCode, c.SourceRecordId, sourceNames),
                    FirstMessage: c.FirstMessageText,
                    StartedBy: c.StartedByUserId is { } starterId && starterNames.TryGetValue(starterId, out var starterName)
                        ? new ConversationStarter(starterName, starterId == userId)
                        : null,
                    Title: c.Title,
                    IsPinned: c.UserState?.IsPinned ?? false,
                    SectionId: c.UserState?.SectionId))
                .ToList();

            return new ConversationListResponse(items, totalCount);
        }

        /// <summary>
        /// Adı aramaya uyan müşterilerin kayıtları: müşteri için açılan sohbet listede onun adıyla görünür, ad mesajlarda geçmeyebilir.
        /// </summary>
        private async Task<List<Guid>> FindSourceRecordIdsAsync(Guid companyId, string searchTerm)
        {
            var sources = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.SourceAppCode != null && c.SourceRecordId != null)
                .OrderByDescending(c => c.LastMessageDate ?? c.CreatedDate)
                .Take(MaxSearchedSources)
                .Select(c => new AiChatSourceRequest(c.SourceAppCode!, c.SourceRecordId!.Value))
                .ToListAsync();
            if (sources.Count == 0)
                return [];

            var names = await _sourceService.GetCustomerNamesAsync(companyId, sources);
            return names
                .Where(name => CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                    FoldDotlessI(name.Value), searchTerm, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                .Select(name => name.Key)
                .ToList();
        }

        /// <summary>"İade", "iade", "IADE" ve "ıade" aynı sayılır; diğer Türkçe harfleri (ş/s, ç/c…) karşılaştırma kuralı eşler.</summary>
        private static string FoldDotlessI(string text) => text.Replace('ı', 'i').Replace('İ', 'i');

        private static ConversationSource? ToSource(string? appCode, Guid? recordId, IReadOnlyDictionary<Guid, string> names)
            => appCode is not null && recordId is { } id
                ? new ConversationSource(appCode, id, names.GetValueOrDefault(id))
                : null;

        /// <inheritdoc />
        public async Task<ConversationMessagesResponse> GetConversationMessagesAsync(Guid userId, Guid conversationId)
        {
            var conversation = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => new { c.CompanyId, c.SourceAppCode, c.SourceRecordId, c.IsArchived })
                .FirstOrDefaultAsync()
                ?? throw AppErrors.ConversationNotFound;

            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, conversation.CompanyId);

            var sourceNames = conversation is { SourceAppCode: { } sourceAppCode, SourceRecordId: { } sourceRecordId }
                ? await _sourceService.GetCustomerNamesAsync(conversation.CompanyId, [new AiChatSourceRequest(sourceAppCode, sourceRecordId)])
                : new Dictionary<Guid, string>();

            // Mesajlardan önce bakılır: bu arada biten cevap listede yer alır
            var isAnswering = _concurrencyLimiter.IsConversationBusy(conversationId);
            var progress = _runTracker.Find(conversationId, userId);
            var messageEntities = await _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.CreatedDate)
                .ToListAsync();

            var attachments = await _attachmentService.GetByConversationAsync(conversationId);
            var askers = ResolveAskers(messageEntities);
            var otherAskerNames = await GetUserNamesAsync(askers.Values.Where(id => id != userId));

            var messages = messageEntities
                .Select(m =>
                {
                    var renderPayload = DeserializeRenderPayload(m.RenderPayloadJson);
                    Guid? askerId = askers.TryGetValue(m.Id, out var id) ? id : null;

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
                        m.IsLiked,
                        askerId is { } otherAskerId ? otherAskerNames.GetValueOrDefault(otherAskerId) : null,
                        renderPayload?.FollowUpQuestions,
                        IsMine: askerId == userId,
                        Sources: renderPayload?.Sources,
                        Summary: renderPayload?.Summary,
                        Attachments: attachments.GetValueOrDefault(m.Id),
                        Memories: VisibleMemories(renderPayload?.Memories, m.CreatedUserId, userId));
                })
                .ToList();

            return new ConversationMessagesResponse(
                ConversationId: conversationId,
                CustomerDetail: null,
                Messages: messages,
                Tags: new List<ConversationTagItem>(),
                Notes: new List<ConversationNoteItem>(),
                Orders: new List<ConversationOrderSummary>(),
                TotalCount: messages.Count,
                Source: ToSource(conversation.SourceAppCode, conversation.SourceRecordId, sourceNames),
                IsArchived: conversation.IsArchived,
                IsAnswering: isAnswering,
                Progress: progress);
        }

        /// <summary>
        /// Soruların (mesaj kimliği) soran kullanıcıları. Eski sorular kullanıcısız kaydedilmiştir (CreatedUserId boş); onlarda soran,
        /// soruya gelen cevabın kullanıcısıdır. Cevapsız kalmış eski sorunun soranı bilinmez, listede yer almaz.
        /// </summary>
        /// <param name="messages">Eskiden yeniye</param>
        private static Dictionary<Guid, Guid> ResolveAskers(List<Message> messages)
        {
            var askers = new Dictionary<Guid, Guid>();
            Guid? answeredUserId = null;

            for (var index = messages.Count - 1; index >= 0; index--)
            {
                var message = messages[index];
                if (message.Source != UserSource)
                    answeredUserId = message.CreatedUserId;
                else if ((message.CreatedUserId ?? answeredUserId) is { } askerId)
                    askers[message.Id] = askerId;
            }

            return askers;
        }

        /// <summary>
        /// Cevabın altındaki hafıza işlemlerinden okuyana gösterilenler: firma kaydı herkese, kişisel kayıt yalnız soruyu sorana
        /// (cevabın kullanıcısı). Firmada ortak sohbeti açan başkası, soranın kişisel hafızasının başlığını görmez.
        /// </summary>
        private static List<AiChatMemoryNote> VisibleMemories(List<AiChatMemoryNote> memories, Guid? answeredUserId, Guid userId)
        {
            if (memories is null || answeredUserId == userId)
                return memories;

            var visible = memories.Where(note => note.Scope != Ai.Application.DTOs.KnowledgeBase.AiMemoryScopes.Personal).ToList();
            return visible.Count > 0 ? visible : null;
        }

        /// <summary>Kullanıcıların adı soyadı; silinmiş ya da adı boş kullanıcı listede yoktur.</summary>
        private async Task<Dictionary<Guid, string>> GetUserNamesAsync(IEnumerable<Guid> userIds)
        {
            var ids = userIds.Distinct().ToList();
            if (ids.Count == 0)
                return [];

            var users = await _context.Users
                .AsNoTracking()
                .Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.Name, u.LastName })
                .ToListAsync();

            return users
                .Select(u => (u.Id, Name: $"{u.Name} {u.LastName}".Trim()))
                .Where(u => u.Name.Length > 0)
                .ToDictionary(u => u.Id, u => u.Name);
        }

        /// <summary>
        /// Conversation'a ait mesaj, token, maliyet ve kota istatistiklerini döner.
        /// </summary>
        public async Task<ConversationStatsResponse> GetConversationStatsAsync(Guid conversationId)
        {
            var companyId = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => (Guid?)c.CompanyId)
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException($"Konuşma bulunamadı: {conversationId}");

            var userSource = nameof(AiMessageSource.user);
            var assistantSource = nameof(AiMessageSource.assistant);
            var functionCallRole = nameof(AiMessageSource.function_call);

            // GroupBy(constant) → tüm aggregate'ler tek SQL sorgusunda hesaplanır
            var messageStats = await _context.Messages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Total = g.Count(),
                    User = g.Count(m => m.Source == userSource),
                    Assistant = g.Count(m => m.Source == assistantSource),
                    FirstDate = g.Min(m => (DateTime?)m.CreatedDate),
                    LastDate = g.Max(m => (DateTime?)m.CreatedDate)
                })
                .FirstOrDefaultAsync();

            var tokenStats = await _context.AiMessages
                .AsNoTracking()
                .Where(m => m.ConversationId == conversationId)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    ToolCalls = g.Count(m => m.Role == functionCallRole),
                    InputTokens = g.Sum(m => (long)(m.InputTokens ?? 0)),
                    OutputTokens = g.Sum(m => (long)(m.OutputTokens ?? 0)),
                    TotalTokens = g.Sum(m => (long)(m.TotalTokens ?? 0)),
                    CostUsd = g.Sum(m => m.CostUsd ?? 0m)
                })
                .FirstOrDefaultAsync();

            var requestStats = await _context.AiRequestLogs
                .AsNoTracking()
                .Where(l => l.ConversationId == conversationId)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Total = g.Count(),
                    Failed = g.Count(l => !l.IsSuccess),
                    AverageDurationMs = g.Average(l => (double?)l.DurationMs)
                })
                .FirstOrDefaultAsync();

            var lastModel = await _context.AiRequestLogs
                .AsNoTracking()
                .Where(l => l.ConversationId == conversationId && l.IsSuccess && l.Model != null)
                .OrderByDescending(l => l.CreatedDate)
                .Select(l => l.Model)
                .FirstOrDefaultAsync();

            var aiCredit = await _aiCreditService.GetStatusAsync(companyId);

            return new ConversationStatsResponse(
                ConversationId: conversationId,
                TotalMessageCount: messageStats?.Total ?? 0,
                UserMessageCount: messageStats?.User ?? 0,
                AssistantMessageCount: messageStats?.Assistant ?? 0,
                ToolCallCount: tokenStats?.ToolCalls ?? 0,
                TotalInputTokens: tokenStats?.InputTokens ?? 0,
                TotalOutputTokens: tokenStats?.OutputTokens ?? 0,
                TotalTokens: tokenStats?.TotalTokens ?? 0,
                TotalCostUsd: tokenStats?.CostUsd ?? 0m,
                AiRequestCount: requestStats?.Total ?? 0,
                FailedAiRequestCount: requestStats?.Failed ?? 0,
                AverageAiRequestDurationMs: requestStats?.AverageDurationMs is double avg ? (long)Math.Round(avg) : null,
                LastModel: lastModel,
                FirstMessageDate: messageStats?.FirstDate,
                LastMessageDate: messageStats?.LastDate,
                AiCredit: aiCredit);
        }

        /// <inheritdoc />
        public async Task SetMessageReactionAsync(Guid userId, Guid conversationId, Guid messageId, bool? isLiked, string? reason = null, string? description = null)
        {
            await EnsureCanViewConversationAsync(userId, conversationId);

            var affectedRows = await _context.Messages
                .Where(m => m.Id == messageId && m.ConversationId == conversationId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(m => m.IsLiked, isLiked)
                    .SetProperty(m => m.UpdatedDate, DateTime.Now));

            if (affectedRows == 0)
                throw AppErrors.MessageNotFound;

            // Both fields are optional on the screen, so a description alone is kept as well
            var hasFeedback = !string.IsNullOrWhiteSpace(reason) || !string.IsNullOrWhiteSpace(description);
            if (isLiked.HasValue && hasFeedback)
            {
                var reactionReason = new Ai.Domain.Entities.MessageReactionReason
                {
                    Id = Guid.NewGuid(),
                    MessageId = messageId,
                    UserId = userId,
                    IsLiked = isLiked.Value,
                    Reason = reason?.Trim() ?? string.Empty,
                    Description = description?.Trim(),
                    CreatedDate = DateTime.Now,
                    UpdatedDate = DateTime.Now
                };

                await _context.MessageReactionReasons.AddAsync(reactionReason);
                await _context.SaveChangesAsync();
            }
        }

        /// <inheritdoc />
        public async Task MarkMessageSeenAsync(Guid userId, Guid conversationId, Guid messageId)
        {
            await GetAccessibleConversationCompanyIdAsync(userId, conversationId);

            var affectedRows = await _context.Messages
                .Where(m => m.Id == messageId && m.ConversationId == conversationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(m => m.IsRead, true));

            if (affectedRows == 0)
                throw AppErrors.MessageNotFound;
        }

        public async Task<List<MessageReactionReasonResponse>> GetMessageReactionReasonsAsync(Guid conversationId, Guid messageId)
        {
            var messageExists = await _context.Messages
                .AnyAsync(m => m.Id == messageId && m.ConversationId == conversationId);

            if (!messageExists)
                throw AppErrors.MessageNotFound;

            return await _context.MessageReactionReasons
                .AsNoTracking()
                .Where(r => r.MessageId == messageId)
                .OrderByDescending(r => r.CreatedDate)
                .Select(r => MapReactionReason(r))
                .ToListAsync();
        }

        public async Task<List<MessageReactionReasonResponse>> GetConversationReactionReasonsAsync(Guid conversationId)
        {
            var conversationExists = await _context.Conversations.AnyAsync(c => c.Id == conversationId);

            if (!conversationExists)
                throw AppErrors.ConversationNotFound;

            return await _context.MessageReactionReasons
                .AsNoTracking()
                .Where(r => r.Message!.ConversationId == conversationId)
                .OrderByDescending(r => r.CreatedDate)
                .Select(r => MapReactionReason(r))
                .ToListAsync();
        }

        public async Task DeleteMessageReactionReasonAsync(Guid id)
        {
            var entity = await _context.MessageReactionReasons.FirstOrDefaultAsync(r => r.Id == id)
                ?? throw AppErrors.MessageReactionReasonNotFound;

            _context.MessageReactionReasons.Remove(entity);
            await _context.SaveChangesAsync();
        }

        // ---- Helpers ----

        /// <summary>
        /// Same rule as reading the messages: the user's own company, or a system administrator reviewing another company's
        /// conversation.
        /// </summary>
        private async Task EnsureCanViewConversationAsync(Guid userId, Guid conversationId)
        {
            var conversation = await _context.Conversations
                .AsNoTracking()
                .Where(c => c.Id == conversationId)
                .Select(c => new { c.CompanyId })
                .FirstOrDefaultAsync()
                ?? throw AppErrors.ConversationNotFound;

            await _companyAccessService.EnsureCanAccessCompanyAsync(userId, conversation.CompanyId);
        }

        private async Task SetArchivedAsync(Guid userId, Guid id, bool isArchived)
        {
            await GetAccessibleConversationCompanyIdAsync(userId, id);
            await SetFlagAsync(id, c => c.IsArchived = isArchived);
        }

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

        private static MessageReactionReasonResponse MapReactionReason(MessageReactionReason r) => new(
            Id: r.Id,
            MessageId: r.MessageId,
            UserId: r.UserId,
            IsLiked: r.IsLiked,
            Reason: r.Reason,
            Description: r.Description,
            CreatedDate: r.CreatedDate);
    }
}
