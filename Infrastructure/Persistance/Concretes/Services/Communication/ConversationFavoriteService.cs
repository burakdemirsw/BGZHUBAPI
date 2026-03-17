using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.ConversationFavorite;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    public class ConversationFavoriteService : IConversationFavoriteService
    {
        private readonly IConversationFavoriteRepository _favoriteRepository;

        public ConversationFavoriteService(IConversationFavoriteRepository favoriteRepository)
        {
            _favoriteRepository = favoriteRepository;
        }

        public async Task<List<ConversationFavoriteResponse>> GetAllAsync()
        {
            var items = await _favoriteRepository
                .GetAll(tracking: false)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationFavoriteResponse> GetByIdAsync(Guid id)
        {
            var favorite = await _favoriteRepository.GetByIdAsync(id);
            if (favorite is null)
                throw AppErrors.ConversationFavoriteNotFound;

            return MapToResponse(favorite);
        }

        public async Task<List<ConversationFavoriteResponse>> GetByUserIdAsync(Guid userId)
        {
            var items = await _favoriteRepository
                .GetWhere(f => f.UserId == userId, tracking: false)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<List<ConversationFavoriteResponse>> GetByConversationIdAsync(Guid conversationId)
        {
            var items = await _favoriteRepository
                .GetWhere(f => f.ConversationId == conversationId, tracking: false)
                .ToListAsync();

            return items.Select(MapToResponse).ToList();
        }

        public async Task<ConversationFavoriteResponse> AddFavoriteAsync(AddFavoriteRequest request)
        {
            // Zaten favorilerde mi kontrol et
            var existing = await _favoriteRepository
                .GetSingleAsync(f => f.UserId == request.UserId && f.ConversationId == request.ConversationId, tracking: false);

            if (existing is not null)
                throw AppErrors.ConversationFavoriteAlreadyExists;

            var favorite = new ConversationFavorite
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                ConversationId = request.ConversationId,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _favoriteRepository.AddAsync(favorite);
            await _favoriteRepository.SaveChangesAsync();

            return MapToResponse(favorite);
        }

        public async Task AddFavoritesAsync(AddFavoritesRequest request)
        {
            foreach (var conversationId in request.ConversationIds)
            {
                // Zaten favorilerde mi kontrol et
                var existing = await _favoriteRepository
                    .GetSingleAsync(f => f.UserId == request.UserId && f.ConversationId == conversationId, tracking: false);

                if (existing is null)
                {
                    var favorite = new ConversationFavorite
                    {
                        Id = Guid.NewGuid(),
                        UserId = request.UserId,
                        ConversationId = conversationId,
                        CreatedDate = DateTime.UtcNow,
                        UpdatedDate = DateTime.UtcNow
                    };
                    await _favoriteRepository.AddAsync(favorite);
                }
            }
            await _favoriteRepository.SaveChangesAsync();
        }

        public async Task RemoveFavoriteAsync(Guid userId, Guid conversationId)
        {
            var favorite = await _favoriteRepository
                .GetSingleAsync(f => f.UserId == userId && f.ConversationId == conversationId);

            if (favorite is null)
                throw AppErrors.ConversationFavoriteNotFound;

            _favoriteRepository.Remove(favorite);
            await _favoriteRepository.SaveChangesAsync();
        }

        public async Task RemoveAllFavoritesByUserIdAsync(Guid userId)
        {
            var items = await _favoriteRepository
                .GetWhere(f => f.UserId == userId)
                .ToListAsync();

            foreach (var item in items)
            {
                _favoriteRepository.Remove(item);
            }
            await _favoriteRepository.SaveChangesAsync();
        }

        public async Task RemoveAllFavoritesByConversationIdAsync(Guid conversationId)
        {
            var items = await _favoriteRepository
                .GetWhere(f => f.ConversationId == conversationId)
                .ToListAsync();

            foreach (var item in items)
            {
                _favoriteRepository.Remove(item);
            }
            await _favoriteRepository.SaveChangesAsync();
        }

        public async Task<bool> IsFavoriteAsync(Guid userId, Guid conversationId)
        {
            var favorite = await _favoriteRepository
                .GetSingleAsync(f => f.UserId == userId && f.ConversationId == conversationId, tracking: false);

            return favorite is not null;
        }

        private static ConversationFavoriteResponse MapToResponse(ConversationFavorite entity)
        {
            return new ConversationFavoriteResponse(
                entity.Id,
                entity.UserId,
                entity.ConversationId,
                entity.CreatedDate
            );
        }
    }
}
