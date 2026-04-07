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
using Domain.Enums;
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
        private readonly ICustomerAddressRepository _customerAddressRepository;
        private readonly IOrderRepository _orderRepository;
        private readonly ICustomerRepository _customerRepository;
        private readonly ISocialMediaAccountRepository _socialMediaAccountRepository;
        private readonly ICustomerDescriptionRepository _customerDescriptionRepository;
        private readonly IIntegrationRepository _integrationRepository;
        private readonly IIntegrationUserRepository _integrationUserRepository;
        private readonly IUserSocialMediaAccountRepository _userSocialMediaAccountRepository;

        public ConversationService(
            IConversationRepository conversationRepository,
            IRepository<UserIntegrationUserSocialMediaAccount> userIntSmaRepository,
            IMessageRepository messageRepository,
            IConversationTagRepository conversationTagRepository,
            IConversationNoteRepository conversationNoteRepository,
            ICustomerAddressRepository customerAddressRepository,
            IOrderRepository orderRepository,
            ICustomerRepository customerRepository,
            ISocialMediaAccountRepository socialMediaAccountRepository,
            ICustomerDescriptionRepository customerDescriptionRepository,
            IIntegrationRepository integrationRepository,
            IIntegrationUserRepository integrationUserRepository,
            IUserSocialMediaAccountRepository userSocialMediaAccountRepository)
        {
            _conversationRepository = conversationRepository;
            _userIntSmaRepository = userIntSmaRepository;
            _messageRepository = messageRepository;
            _conversationTagRepository = conversationTagRepository;
            _conversationNoteRepository = conversationNoteRepository;
            _customerAddressRepository = customerAddressRepository;
            _orderRepository = orderRepository;
            _customerRepository = customerRepository;
            _socialMediaAccountRepository = socialMediaAccountRepository;
            _customerDescriptionRepository = customerDescriptionRepository;
            _integrationRepository = integrationRepository;
            _integrationUserRepository = integrationUserRepository;
            _userSocialMediaAccountRepository = userSocialMediaAccountRepository;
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
                ConversationTypeId = request.ConversationTypeId,
                IsFavorite = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                IsEscalateToHuman = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();

            return MapToResponse(conversation);
        }

        /// <summary>
        /// Şirketin test müşterisi ile yeni bir sohbet oluşturur.
        /// Test müşterisi yoksa otomatik oluşturulur.
        /// </summary>
        public async Task<Guid> CreateTestConversationAsync(Guid companyId, Guid userId, string firstName, string lastName, Guid? userIntSmaId = null)
        {
            var testCustomer = await _customerRepository
                .GetWhere(c => c.CompanyId == companyId && c.CustomerTypeId == CustomerTypeDefaults.Test && c.Status == 1, tracking: false)
                .OrderByDescending(c => c.CreatedDate)
                .FirstOrDefaultAsync();

            if (testCustomer is null)
            {
                testCustomer = await CreateTestCustomerAsync(companyId, userId, firstName, lastName);
            }

            var resolvedUserIntSmaId = userIntSmaId
                ?? await GetOrCreateSellenticAiUserIntSmaAsync(companyId, userId);

            var conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                UserIntegrationUserSocialMediaAccountId = resolvedUserIntSmaId,
                CustomerId = testCustomer.Id,
                CompanyId = companyId,
                ConversationTypeId = ConversationTypeDefaults.Test,
                IsFavorite = false,
                IsBlocked = false,
                IsArchived = false,
                IsLocked = false,
                IsEscalateToHuman = false,
                IsTest = true,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _conversationRepository.AddAsync(conversation);
            await _conversationRepository.SaveChangesAsync();

            return conversation.Id;
        }

        private async Task<Customer> CreateTestCustomerAsync(Guid companyId, Guid userId, string firstName, string lastName)
        {
            var socialMediaAccount = await _socialMediaAccountRepository
                .GetWhere(s => !s.IsBlocked, tracking: false)
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException("Aktif sosyal medya hesabı bulunamadı.");

            var now = DateTime.Now;
            var fullName = $"{firstName} {lastName}".Trim();

            var customer = new Customer
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                SocialMediaAccountId = socialMediaAccount.Id,
                CompanyId = companyId,
                CustomerTypeId = CustomerTypeDefaults.Test,
                PlatformAccountId = $"test_{companyId:N}_{now.Ticks}",
                PlatformUsername = fullName,
                PlatformName = fullName,
                Status = 1,
                IsBlocked = false,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _customerRepository.AddAsync(customer);
            await _customerRepository.SaveChangesAsync();

            var description = new CustomerDescription
            {
                Id = Guid.NewGuid(),
                CustomerId = customer.Id,
                LangCode = "tr",
                FirstName = firstName,
                LastName = lastName,
                Description = "Test sohbeti için otomatik oluşturulan test müşterisi",
                CreatedDate = now,
                UpdatedDate = now
            };

            await _customerDescriptionRepository.AddAsync(description);
            await _customerDescriptionRepository.SaveChangesAsync();

            return customer;
        }

        /// <summary>
        /// Şirket için SellenticAI entegrasyonuna ait UserIntegrationUserSocialMediaAccount kaydını bulur veya oluşturur.
        /// Integration ve SocialMediaAccount tablosunda "SellenticAI" adına sahip kayıtları kullanır.
        /// </summary>
        private async Task<Guid> GetOrCreateSellenticAiUserIntSmaAsync(Guid companyId, Guid userId)
        {
            const string sellenticAi = "SellenticAI";

            // Mevcut kaydı ara
            var existing = await _userIntSmaRepository
                .GetWhere(x => x.CompanyId == companyId
                    && x.IntegrationUser.Integration.IntegrationDescription == sellenticAi
                    && x.UserSocialMediaAccount.SocialMediaAccount.Name == sellenticAi,
                    tracking: false)
                .FirstOrDefaultAsync();

            if (existing is not null)
                return existing.Id;

            // SellenticAI Integration'ı bul
            var integration = await _integrationRepository
                .GetWhere(i => i.IntegrationDescription == sellenticAi, tracking: false)
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException("SellenticAI entegrasyonu bulunamadı.");

            // SellenticAI SocialMediaAccount'u bul
            var socialMediaAccount = await _socialMediaAccountRepository
                .GetWhere(s => s.Name == sellenticAi && !s.IsBlocked, tracking: false)
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException("SellenticAI sosyal medya hesabı bulunamadı.");

            // IntegrationUser bul veya oluştur
            var integrationUser = await _integrationUserRepository
                .GetWhere(iu => iu.IntegrationId == integration.Id && iu.CompanyId == companyId && iu.UserId == userId, tracking: false)
                .FirstOrDefaultAsync();

            if (integrationUser is null)
            {
                var now = DateTime.Now;
                integrationUser = new IntegrationUser
                {
                    Id = Guid.NewGuid(),
                    IntegrationId = integration.Id,
                    UserId = userId,
                    CompanyId = companyId,
                    IsBlocked = false,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _integrationUserRepository.AddAsync(integrationUser);
                await _integrationUserRepository.SaveChangesAsync();
            }

            // UserSocialMediaAccount bul veya oluştur
            var userSma = await _userSocialMediaAccountRepository
                .GetWhere(us => us.SocialMediaAccountId == socialMediaAccount.Id && us.CompanyId == companyId && us.UserId == userId, tracking: false)
                .FirstOrDefaultAsync();

            if (userSma is null)
            {
                var now = DateTime.Now;
                userSma = new UserSocialMediaAccount
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    UserId = userId,
                    SocialMediaAccountId = socialMediaAccount.Id,
                    IsBlocked = false,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _userSocialMediaAccountRepository.AddAsync(userSma);
                await _userSocialMediaAccountRepository.SaveChangesAsync();
            }

            // UserIntegrationUserSocialMediaAccount oluştur
            var now2 = DateTime.Now;
            var userIntSma = new UserIntegrationUserSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                IntegrationUserId = integrationUser.Id,
                UserSocialMediaAccountId = userSma.Id,
                UserId = userId,
                CreatedDate = now2,
                UpdatedDate = now2
            };

            await _userIntSmaRepository.AddAsync(userIntSma);
            await _userIntSmaRepository.SaveChangesAsync();

            return userIntSma.Id;
        }

        public async Task UpdateAsync(Guid id, UpdateConversationRequest request)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.UserIntegrationUserSocialMediaAccountId = request.UserIntegrationUserSocialMediaAccountId;
            conversation.CustomerId = request.CustomerId;
            conversation.CompanyId = request.CompanyId;
            conversation.ConversationTypeId = request.ConversationTypeId;
            conversation.LastMessageDate = request.LastMessageDate;
            conversation.IsFavorite = request.IsFavorite;
            conversation.IsBlocked = request.IsBlocked;
            conversation.IsArchived = request.IsArchived;
            conversation.IsLocked = request.IsLocked;
            conversation.IsEscalateToHuman = request.IsEscalateToHuman;
            conversation.UpdatedDate = DateTime.Now;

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
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnarchiveAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsArchived = false;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task BlockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsBlocked = true;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnblockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsBlocked = false;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task FavoriteAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsFavorite = true;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnfavoriteAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsFavorite = false;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task LockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsLocked = true;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnlockAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsLocked = false;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task EscalateToHumanAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsEscalateToHuman = true;
            conversation.UpdatedDate = DateTime.Now;

            _conversationRepository.Update(conversation);
            await _conversationRepository.SaveChangesAsync();
        }

        public async Task UnescalateToHumanAsync(Guid id)
        {
            var conversation = await _conversationRepository.GetByIdAsync(id);
            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            conversation.IsEscalateToHuman = false;
            conversation.UpdatedDate = DateTime.Now;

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
                    new ConversationTypeSidebarItem(ConversationFilterType.Messages, "Gelen Mesajlar", 0),
                    new ConversationTypeSidebarItem(ConversationFilterType.ArchivedMessages, "Arşivlenenler", 0),
                    new ConversationTypeSidebarItem(ConversationFilterType.LockedMessages, "Kilitlenenler", 0),
                    new ConversationTypeSidebarItem(ConversationFilterType.EscalatedMessages, "Temsilciye Aktarılanlar", 0),
                    new ConversationTypeSidebarItem(ConversationFilterType.TestMessages, "Test Konuşmaları", 0)
                ]);
            }

            var conversations = await _conversationRepository
                .GetWhere(c => userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId), tracking: false)
                .ToListAsync();

            var messagesCount = conversations.Count(c => !c.IsArchived && !c.IsLocked && !c.IsEscalateToHuman && !c.IsTest);
            var archivedCount = conversations.Count(c => c.IsArchived);
            var lockedCount = conversations.Count(c => c.IsLocked);
            var escalatedCount = conversations.Count(c => c.IsEscalateToHuman);
            var testCount = conversations.Count(c => c.IsTest);

            return new ConversationSidebarResponse([
                new ConversationTypeSidebarItem(ConversationFilterType.Messages, "Gelen Mesajlar", messagesCount),
                new ConversationTypeSidebarItem(ConversationFilterType.ArchivedMessages, "Arşivlenenler", archivedCount),
                new ConversationTypeSidebarItem(ConversationFilterType.LockedMessages, "Kilitlenenler", lockedCount),
                new ConversationTypeSidebarItem(ConversationFilterType.EscalatedMessages, "Temsilciye Aktarılanlar", escalatedCount),
                new ConversationTypeSidebarItem(ConversationFilterType.TestMessages, "Test Konuşmaları", testCount)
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
                .GetWhere(c => userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId), tracking: false)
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
                ConversationFilterType.ArchivedMessages => query.Where(c => c.IsArchived),
                ConversationFilterType.LockedMessages => query.Where(c => c.IsLocked),
                ConversationFilterType.EscalatedMessages => query.Where(c => c.IsEscalateToHuman),
                ConversationFilterType.TestMessages => query.Where(c => c.IsTest),
                _ => query.Where(c => !c.IsArchived && !c.IsLocked && !c.IsEscalateToHuman && !c.IsTest) // Messages (default)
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

            var headers = conversations.Select(c =>
            {
                var customerName = c.Customer?.PlatformName ?? c.Customer?.PlatformUsername ?? "Bilinmeyen";
                var lastMessage = c.Messages?.FirstOrDefault();
                var unreadCount = c.Messages?.Count(m => !m.IsRead) ?? 0;
                var socialMediaPhotoUrl = c.UserIntegrationUserSocialMediaAccount?.UserSocialMediaAccount?.SocialMediaAccount?.PhotoUrl;
                var integrationPhotoUrl = c.UserIntegrationUserSocialMediaAccount?.IntegrationUser?.Integration?.PhotoUrl;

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
                    IsArchived: c.IsArchived,
                    IsEscalateToHuman: c.IsEscalateToHuman,
                    IsTest: c.IsTest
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
                .GetWhere(c => c.Id == conversationId && userIntSmaIds.Contains(c.UserIntegrationUserSocialMediaAccountId), tracking: false)
                .Include(c => c.Customer)
                    .ThenInclude(cu => cu!.Descriptions)
                .Include(c => c.Customer)
                    .ThenInclude(cu => cu!.Contacts.Where(cc => !cc.IsBlocked))
                        .ThenInclude(cc => cc.ContactType)
                .FirstOrDefaultAsync();

            if (conversation is null)
                throw AppErrors.ConversationNotFound;

            var customerId = conversation.CustomerId;

            // Mesajlar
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

            // Tags
            var tags = await _conversationTagRepository
                .GetWhere(ct => ct.ConversationId == conversationId, tracking: false)
                .Include(ct => ct.Tag)
                .Select(ct => new ConversationTagItem(ct.Tag.Id, ct.Tag.Name, ct.Tag.ColorCode))
                .ToListAsync();

            // Notes
            var notes = await _conversationNoteRepository
                .GetWhere(cn => cn.ConversationId == conversationId, tracking: false)
                .OrderByDescending(cn => cn.CreatedDate)
                .Select(cn => new ConversationNoteItem(cn.Id, cn.NoteText, cn.CreatedDate))
                .ToListAsync();

            // Customer detail
            ConversationCustomerDetail? customerDetail = null;
            var customer = conversation.Customer;
            if (customer is not null)
            {
                var trDesc = customer.Descriptions?.FirstOrDefault(d => d.LangCode == "tr");

                var addresses = await _customerAddressRepository
                    .GetWhere(a => a.CustomerId == customerId && !a.IsBlocked, tracking: false)
                    .Include(a => a.City)
                    .Include(a => a.District)
                    .ToListAsync();

                customerDetail = new ConversationCustomerDetail(
                    CustomerId: customer.Id,
                    FirstName: trDesc?.FirstName,
                    LastName: trDesc?.LastName,
                    PlatformUsername: customer.PlatformUsername,
                    PlatformName: customer.PlatformName,
                    Status: customer.Status,
                    IsBlocked: customer.IsBlocked,
                    Contacts: customer.Contacts?
                        .Select(c => new ConversationCustomerContact(c.Id, c.ContactType?.Name ?? "Bilinmiyor", c.Value, c.IsDefault))
                        .ToList() ?? [],
                    Addresses: addresses
                        .Select(a => new ConversationCustomerAddress(a.Id, a.City?.Name, a.District?.Name, a.AddressLine, a.IsDefault))
                        .ToList());
            }

            // Orders
            var orders = await _orderRepository
                .GetWhere(o => o.ConversationId == conversationId, tracking: false)
                .Include(o => o.OrderStatus)
                .Include(o => o.PaymentType)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.CreatedDate)
                .ToListAsync();

            var orderSummaries = orders.Select(o => new ConversationOrderSummary(
                OrderId: o.Id,
                IntegrationOrderNo: o.IntegrationOrderNo,
                OrderStatusName: o.OrderStatus?.Name,
                PaymentTypeName: o.PaymentType?.Name,
                OrderDate: o.OrderDate,
                CurrencyCode: o.CurrencyCode,
                TotalAmount: o.OrderItems.Sum(oi => oi.TotalPrice),
                ItemCount: o.OrderItems.Count,
                IsCompleted: o.IsCompleted,
                IsCancel: o.IsCancel,
                CreatedDate: o.CreatedDate
            )).ToList();

            return new ConversationMessagesResponse(
                ConversationId: conversationId,
                CustomerDetail: customerDetail,
                Messages: chatMessages,
                Tags: tags,
                Notes: notes,
                Orders: orderSummaries,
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
                c.ConversationTypeId,
                customerName,
                c.LastMessageDate,
                c.IsFavorite,
                c.IsBlocked,
                c.IsArchived,
                c.IsLocked,
                c.IsEscalateToHuman,
                c.IsTest,
                c.CreatedDate,
                c.UpdatedDate);
        }
    }
}



