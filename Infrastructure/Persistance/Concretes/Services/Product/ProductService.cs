using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Product;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class ProductService : IProductService
    {
        private readonly IProductRepository _productRepository;

        public ProductService(IProductRepository productRepository)
        {
            _productRepository = productRepository;
        }

        public async Task<PagedResult<ProductResponse>> GetAllAsync(ProductFilterRequest filter)
        {
            var query = _productRepository.GetAll(tracking: false);
            query.Where(p => p.CompanyId == filter.CompanyId);
            // Filtreleme
            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var searchTerm = filter.SearchTerm.ToLower();
                query = query.Where(p => 
                    p.Name.ToLower().Contains(searchTerm) ||
                    p.ProductCode.ToLower().Contains(searchTerm) ||
                    (p.Description != null && p.Description.ToLower().Contains(searchTerm)) ||
                    (p.Brand != null && p.Brand.ToLower().Contains(searchTerm)));
            }

            if (!string.IsNullOrWhiteSpace(filter.ItemCode))
                query = query.Where(p => p.ItemCode != null && p.ItemCode.Contains(filter.ItemCode));

            if (!string.IsNullOrWhiteSpace(filter.Barcode))
                query = query.Where(p => p.Barcode != null && p.Barcode.Contains(filter.Barcode));

            if (!string.IsNullOrWhiteSpace(filter.Name))
                query = query.Where(p => p.Name.ToLower().Contains(filter.Name.ToLower()));

            if (!string.IsNullOrWhiteSpace(filter.Brand))
                query = query.Where(p => p.Brand == filter.Brand);

            if (!string.IsNullOrWhiteSpace(filter.Category))
                query = query.Where(p => p.Category != null && p.Category.Contains(filter.Category));

            if (filter.MinPrice.HasValue)
                query = query.Where(p => p.Price >= filter.MinPrice.Value || p.SalePrice >= filter.MinPrice.Value);

            if (filter.MaxPrice.HasValue)
                query = query.Where(p => p.Price <= filter.MaxPrice.Value || p.SalePrice <= filter.MaxPrice.Value);

            if (filter.IsActive.HasValue)
                query = query.Where(p => p.IsActive == filter.IsActive.Value);

            if (filter.IntegrationUserId.HasValue)
                query = query.Where(p => p.IntegrationUserId == filter.IntegrationUserId.Value);

            // Toplam sayÄ±
            var totalCount = await query.CountAsync();

            // SÄ±ralama
            query = filter.SortBy?.ToLower() switch
            {
                "name" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name),
                "price" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.Price) : query.OrderBy(p => p.Price),
                "brand" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.Brand) : query.OrderBy(p => p.Brand),
                "createddate" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.CreatedDate) : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderByDescending(p => p.CreatedDate)
            };

            // Sayfalama
            var items = await query
                .Skip((filter.PageNumber - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync();

            var responses = items.Select(p => MapToResponse(p)).ToList();

            return PagedResult<ProductResponse>.Create(responses, filter.PageNumber, filter.PageSize, totalCount);
        }

        public async Task<ProductResponse> GetByIdAsync(Guid id)
        {
            var product = await _productRepository.GetByIdAsync(id);
            if (product is null)
                throw AppErrors.ProductNotFound;

            return MapToResponse(product);
        }

        public async Task<ProductResponse> GetByProductCodeAsync(string productCode)
        {
            var product = await _productRepository
                .GetSingleAsync(p => p.ProductCode == productCode, tracking: false);
            if (product is null)
                throw AppErrors.ProductNotFound;

            return MapToResponse(product);
        }

        public async Task<List<ProductResponse>> GetByIntegrationUserIdAsync(Guid integrationUserId)
        {
            var items = await _productRepository
                .GetWhere(p => p.IntegrationUserId == integrationUserId, tracking: false)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
            return items.Select(p => MapToResponse(p)).ToList();
        }

        
        public async Task<PagedResult<ProductResponse>> GetByCompanyIdAsync(Guid companyId, ProductFilterRequest filter)
        {
            var query = _productRepository.GetWhere(p => p.CompanyId == companyId, tracking: false);

            // Filtreleme
            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                var searchTerm = filter.SearchTerm.ToLower();
                query = query.Where(p => 
                    p.Name.ToLower().Contains(searchTerm) ||
                    p.ProductCode.ToLower().Contains(searchTerm) ||
                    (p.Description != null && p.Description.ToLower().Contains(searchTerm)) ||
                    (p.Brand != null && p.Brand.ToLower().Contains(searchTerm)));
            }

            if (!string.IsNullOrWhiteSpace(filter.ItemCode))
                query = query.Where(p => p.ItemCode != null && p.ItemCode.Contains(filter.ItemCode));

            if (!string.IsNullOrWhiteSpace(filter.Barcode))
                query = query.Where(p => p.Barcode != null && p.Barcode.Contains(filter.Barcode));

            if (!string.IsNullOrWhiteSpace(filter.Name))
                query = query.Where(p => p.Name.ToLower().Contains(filter.Name.ToLower()));

            if (!string.IsNullOrWhiteSpace(filter.Brand))
                query = query.Where(p => p.Brand == filter.Brand);

            if (!string.IsNullOrWhiteSpace(filter.Category))
                query = query.Where(p => p.Category != null && p.Category.Contains(filter.Category));

            if (filter.MinPrice.HasValue)
                query = query.Where(p => p.Price >= filter.MinPrice.Value || p.SalePrice >= filter.MinPrice.Value);

            if (filter.MaxPrice.HasValue)
                query = query.Where(p => p.Price <= filter.MaxPrice.Value || p.SalePrice <= filter.MaxPrice.Value);

            if (filter.IsActive.HasValue)
                query = query.Where(p => p.IsActive == filter.IsActive.Value);

            if (filter.IntegrationUserId.HasValue)
                query = query.Where(p => p.IntegrationUserId == filter.IntegrationUserId.Value);

            // Toplam sayı
            var totalCount = await query.CountAsync();

            // Sıralama
            query = filter.SortBy?.ToLower() switch
            {
                "name" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name),
                "price" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.Price) : query.OrderBy(p => p.Price),
                "brand" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.Brand) : query.OrderBy(p => p.Brand),
                "createddate" => (bool)filter.SortDescending ? query.OrderByDescending(p => p.CreatedDate) : query.OrderBy(p => p.CreatedDate),
                _ => query.OrderByDescending(p => p.CreatedDate)
            };

            // Sayfalama
            var items = await query
                .Skip((filter.PageNumber - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .ToListAsync();

            var responses = items.Select(p => MapToResponse(p)).ToList();

            return PagedResult<ProductResponse>.Create(responses, filter.PageNumber, filter.PageSize, totalCount);
        }

        public async Task<ProductResponse> CreateAsync(CreateProductRequest request)
        {
            var product = new Product
            {
                Id = Guid.NewGuid(),
                ProductCode = request.ProductCode,
                Name = request.Name,
                Description = request.Description,
                ImageUrl = request.ImageUrl,
                ProductUrl = request.ProductUrl,
                Brand = request.Brand,
                Category = request.Category,
                Price = request.Price,
                SalePrice = request.SalePrice,
                Currency = request.Currency ?? "TRY",
                Availability = request.Availability,
                Condition = request.Condition,
                ItemGroupId = request.ItemGroupId,
                Color = request.Color,
                Size = request.Size,
                AdditionalImages = request.AdditionalImages,
                IsActive = true,
                IntegrationUserId = request.IntegrationUserId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _productRepository.AddAsync(product);
            await _productRepository.SaveChangesAsync();

            return MapToResponse(product);
        }

        public async Task UpdateAsync(Guid id, UpdateProductRequest request)
        {
            var product = await _productRepository.GetByIdAsync(id);
            if (product is null)
                throw AppErrors.ProductNotFound;

            product.ProductCode = request.ProductCode;
            product.Name = request.Name;
            product.Description = request.Description;
            product.ImageUrl = request.ImageUrl;
            product.ProductUrl = request.ProductUrl;
            product.Brand = request.Brand;
            product.Category = request.Category;
            product.Price = request.Price;
            product.SalePrice = request.SalePrice;
            product.Currency = request.Currency;
            product.Availability = request.Availability;
            product.Condition = request.Condition;
            product.ItemGroupId = request.ItemGroupId;
            product.Color = request.Color;
            product.Size = request.Size;
            product.AdditionalImages = request.AdditionalImages;
            product.IsActive = request.IsActive;
            product.IntegrationUserId = request.IntegrationUserId;
            product.UpdatedDate = DateTime.Now;

            _productRepository.Update(product);
            await _productRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var product = await _productRepository.GetByIdAsync(id);
            if (product is null)
                throw AppErrors.ProductNotFound;

            _productRepository.Remove(product);
            await _productRepository.SaveChangesAsync();
        }

        private static ProductResponse MapToResponse(Product p)
        {
            return new ProductResponse(
                p.Id, p.ProductCode, p.Name, p.Description, p.ImageUrl, p.ProductUrl,
                p.Brand, p.Category, p.Price, p.SalePrice, p.Currency, p.Availability,
                p.Condition, p.ItemGroupId, p.Color, p.Size, p.AdditionalImages,
                p.IsActive, p.IntegrationUserId, p.CreatedDate, p.UpdatedDate);
        }
    }
}

