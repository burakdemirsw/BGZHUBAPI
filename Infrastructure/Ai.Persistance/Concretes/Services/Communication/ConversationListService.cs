using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Ai.Application.DTOs.ConversationListDescription;
using Ai.Application.DTOs.ConversationList;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Ai.Persistance.Concretes.Services.Communication
{
    public class ConversationListService : IConversationListService
    {
        private readonly IConversationListDescriptionRepository _listDescriptionRepository;
        private readonly IConversationListRepository _conversationListRepository;

        public ConversationListService(
            IConversationListDescriptionRepository listDescriptionRepository,
            IConversationListRepository conversationListRepository)
        {
            _listDescriptionRepository = listDescriptionRepository;
            _conversationListRepository = conversationListRepository;
        }

        #region Liste Tanımları (ConversationListDescription)

        public async Task<PagedResult<ConversationListDescriptionResponse>> GetListDescriptionsPagedAsync(PaginationRequest request)
        {
            var query = _listDescriptionRepository.GetAll(tracking: false).AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(ld => ld.Name.ToLower().Contains(searchTerm) ||
                    (ld.Description != null && ld.Description.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "name" => request.SortDescending ? query.OrderByDescending(ld => ld.Name) : query.OrderBy(ld => ld.Name),
                "createddate" => request.SortDescending ? query.OrderByDescending(ld => ld.CreatedDate) : query.OrderBy(ld => ld.CreatedDate),
                _ => query.OrderBy(ld => ld.Name)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            var result = new List<ConversationListDescriptionResponse>();
            foreach (var item in items)
            {
                var conversationCount = await _conversationListRepository
                    .GetWhere(cl => cl.ListId == item.Id, tracking: false)
                    .CountAsync();
                result.Add(MapToDescriptionResponse(item, conversationCount));
            }

            return PagedResult<ConversationListDescriptionResponse>.Create(result, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<ConversationListDescriptionResponse> GetListDescriptionByIdAsync(Guid id)
        {
            var listDescription = await _listDescriptionRepository.GetByIdAsync(id);
            if (listDescription is null)
                throw AppErrors.ConversationListDescriptionNotFound;

            var conversationCount = await _conversationListRepository
                .GetWhere(cl => cl.ListId == id, tracking: false)
                .CountAsync();

            return MapToDescriptionResponse(listDescription, conversationCount);
        }

        public async Task<List<ConversationListDescriptionResponse>> GetListDescriptionsByUserIdAsync(Guid userId)
        {
            var items = await _listDescriptionRepository
                .GetWhere(ld => ld.UserId == userId, tracking: false)
                .ToListAsync();

            var result = new List<ConversationListDescriptionResponse>();
            foreach (var item in items)
            {
                var conversationCount = await _conversationListRepository
                    .GetWhere(cl => cl.ListId == item.Id, tracking: false)
                    .CountAsync();
                result.Add(MapToDescriptionResponse(item, conversationCount));
            }

            return result;
        }

        public async Task<ConversationListDescriptionResponse> CreateListDescriptionAsync(CreateConversationListDescriptionRequest request)
        {
            // Aynı kullanıcı için aynı isimde liste var mı kontrol et
            var existing = await _listDescriptionRepository
                .GetSingleAsync(ld => ld.UserId == request.UserId && ld.Name == request.Name, tracking: false);

            if (existing is not null)
                throw AppErrors.ConversationListDescriptionAlreadyExists;

            var listDescription = new ConversationListDescription
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                Name = request.Name,
                Description = request.Description,
                ColorCode = request.ColorCode,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _listDescriptionRepository.AddAsync(listDescription);
            await _listDescriptionRepository.SaveChangesAsync();

            return MapToDescriptionResponse(listDescription, 0);
        }

        public async Task UpdateListDescriptionAsync(Guid id, UpdateConversationListDescriptionRequest request)
        {
            var listDescription = await _listDescriptionRepository.GetByIdAsync(id);
            if (listDescription is null)
                throw AppErrors.ConversationListDescriptionNotFound;

            // Aynı kullanıcı için aynı isimde başka liste var mı kontrol et
            var existing = await _listDescriptionRepository
                .GetSingleAsync(ld => ld.UserId == listDescription.UserId && ld.Name == request.Name && ld.Id != id, tracking: false);

            if (existing is not null)
                throw AppErrors.ConversationListDescriptionAlreadyExists;

            listDescription.Name = request.Name;
            listDescription.Description = request.Description;
            listDescription.ColorCode = request.ColorCode;
            listDescription.IsBlocked = request.IsBlocked;
            listDescription.UpdatedDate = DateTime.Now;

            _listDescriptionRepository.Update(listDescription);
            await _listDescriptionRepository.SaveChangesAsync();
        }

        public async Task DeleteListDescriptionAsync(Guid id)
        {
            var listDescription = await _listDescriptionRepository.GetByIdAsync(id);
            if (listDescription is null)
                throw AppErrors.ConversationListDescriptionNotFound;

            // Önce listedeki tüm konuşma ilişkilerini sil
            var conversationLists = await _conversationListRepository
                .GetWhere(cl => cl.ListId == id)
                .ToListAsync();

            foreach (var cl in conversationLists)
            {
                _conversationListRepository.Remove(cl);
            }

            _listDescriptionRepository.Remove(listDescription);
            await _listDescriptionRepository.SaveChangesAsync();
        }

        #endregion

        #region Konuşma-Liste İlişkileri (ConversationList)

        public async Task<List<ConversationListResponse>> GetConversationsByListIdAsync(Guid listId)
        {
            var items = await _conversationListRepository
                .GetWhere(cl => cl.ListId == listId, tracking: false)
                .Include(cl => cl.ListDescription)
                .ToListAsync();

            return items.Select(MapToListResponse).ToList();
        }

        public async Task<List<ConversationListResponse>> GetListsByConversationIdAsync(Guid conversationId)
        {
            var items = await _conversationListRepository
                .GetWhere(cl => cl.ConversationId == conversationId, tracking: false)
                .Include(cl => cl.ListDescription)
                .ToListAsync();

            return items.Select(MapToListResponse).ToList();
        }

        public async Task<ConversationListResponse> AddConversationToListAsync(AddConversationToListRequest request)
        {
            // Zaten ekli mi kontrol et
            var existing = await _conversationListRepository
                .GetSingleAsync(cl => cl.ConversationId == request.ConversationId && cl.ListId == request.ListId, tracking: false);

            if (existing is not null)
                throw AppErrors.ConversationListAlreadyExists;

            var conversationList = new ConversationList
            {
                Id = Guid.NewGuid(),
                ConversationId = request.ConversationId,
                ListId = request.ListId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _conversationListRepository.AddAsync(conversationList);
            await _conversationListRepository.SaveChangesAsync();

            // ListDescription'ı yükle
            var result = await _conversationListRepository
                .GetWhere(cl => cl.Id == conversationList.Id, tracking: false)
                .Include(cl => cl.ListDescription)
                .FirstOrDefaultAsync();

            return MapToListResponse(result!);
        }

        public async Task AddConversationsToListAsync(AddConversationsToListRequest request)
        {
            foreach (var conversationId in request.ConversationIds)
            {
                // Zaten ekli mi kontrol et
                var existing = await _conversationListRepository
                    .GetSingleAsync(cl => cl.ConversationId == conversationId && cl.ListId == request.ListId, tracking: false);

                if (existing is null)
                {
                    var conversationList = new ConversationList
                    {
                        Id = Guid.NewGuid(),
                        ConversationId = conversationId,
                        ListId = request.ListId,
                        CreatedDate = DateTime.Now,
                        UpdatedDate = DateTime.Now
                    };
                    await _conversationListRepository.AddAsync(conversationList);
                }
            }
            await _conversationListRepository.SaveChangesAsync();
        }

        public async Task RemoveConversationFromListAsync(Guid conversationId, Guid listId)
        {
            var conversationList = await _conversationListRepository
                .GetSingleAsync(cl => cl.ConversationId == conversationId && cl.ListId == listId);

            if (conversationList is null)
                throw AppErrors.ConversationListNotFound;

            _conversationListRepository.Remove(conversationList);
            await _conversationListRepository.SaveChangesAsync();
        }

        public async Task RemoveAllConversationsFromListAsync(Guid listId)
        {
            var items = await _conversationListRepository
                .GetWhere(cl => cl.ListId == listId)
                .ToListAsync();

            foreach (var item in items)
            {
                _conversationListRepository.Remove(item);
            }
            await _conversationListRepository.SaveChangesAsync();
        }

        public async Task RemoveAllListsFromConversationAsync(Guid conversationId)
        {
            var items = await _conversationListRepository
                .GetWhere(cl => cl.ConversationId == conversationId)
                .ToListAsync();

            foreach (var item in items)
            {
                _conversationListRepository.Remove(item);
            }
            await _conversationListRepository.SaveChangesAsync();
        }

        #endregion

        #region Mapping

        private static ConversationListDescriptionResponse MapToDescriptionResponse(ConversationListDescription entity, int conversationCount)
        {
            return new ConversationListDescriptionResponse(
                entity.Id,
                entity.UserId,
                entity.CompanyId,
                entity.Name,
                entity.Description,
                entity.ColorCode,
                entity.IsBlocked,
                entity.CreatedDate,
                entity.UpdatedDate,
                conversationCount
            );
        }

        private static ConversationListResponse MapToListResponse(ConversationList entity)
        {
            return new ConversationListResponse(
                entity.Id,
                entity.ConversationId,
                entity.ListId,
                entity.ListDescription?.Name,
                entity.ListDescription?.ColorCode,
                entity.CreatedDate
            );
        }

        #endregion
    }
}
