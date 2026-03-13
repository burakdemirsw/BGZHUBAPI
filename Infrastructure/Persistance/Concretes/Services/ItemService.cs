using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Item;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ItemService : IItemService
    {
        private readonly IItemRepository _itemRepository;

        public ItemService(IItemRepository itemRepository)
        {
            _itemRepository = itemRepository;
        }

        public async Task<List<ItemResponse>> GetAllAsync()
        {
            var items = await _itemRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(i => MapToResponse(i)).ToList();
        }

        public async Task<ItemResponse> GetByIdAsync(Guid id)
        {
            var item = await _itemRepository.GetByIdAsync(id);
            if (item is null)
                throw AppErrors.ItemNotFound;

            return MapToResponse(item);
        }

        public async Task<List<ItemResponse>> GetByApplicationIdAsync(Guid applicationId)
        {
            var items = await _itemRepository
                .GetWhere(i => i.ApplicationId == applicationId, tracking: false)
                .ToListAsync();
            return items.Select(i => MapToResponse(i)).ToList();
        }

        public async Task<ItemResponse> CreateAsync(CreateItemRequest request)
        {
            var item = new Item
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                Name = request.Name,
                ItemCode = request.ItemCode,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _itemRepository.AddAsync(item);
            await _itemRepository.SaveChangesAsync();

            return MapToResponse(item);
        }

        public async Task UpdateAsync(Guid id, UpdateItemRequest request)
        {
            var item = await _itemRepository.GetByIdAsync(id);
            if (item is null)
                throw AppErrors.ItemNotFound;

            item.ApplicationId = request.ApplicationId;
            item.Name = request.Name;
            item.ItemCode = request.ItemCode;
            item.IsBlocked = request.IsBlocked;
            item.UpdatedDate = DateTime.UtcNow;

            _itemRepository.Update(item);
            await _itemRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var item = await _itemRepository.GetByIdAsync(id);
            if (item is null)
                throw AppErrors.ItemNotFound;

            _itemRepository.Remove(item);
            await _itemRepository.SaveChangesAsync();
        }

        private static ItemResponse MapToResponse(Item i)
        {
            return new ItemResponse(
                i.Id, i.ApplicationId, i.Name, i.ItemCode,
                i.IsBlocked, i.CreatedDate, i.UpdatedDate);
        }
    }
}
