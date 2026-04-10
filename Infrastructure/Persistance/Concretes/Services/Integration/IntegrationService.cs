using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Integration;
using Application.Constants;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class IntegrationService : IIntegrationService
    {
        private readonly IIntegrationRepository _integrationRepository;
        private readonly IIntegrationUserRepository _integrationUserRepository;
        private readonly IIntegrationPropertyRepository _integrationPropertyRepository;
        private readonly IUserSocialMediaAccountRepository _userSocialMediaAccountRepository;
        private readonly IUserIntegrationUserSocialMediaAccountRepository _userIntegrationUserSocialMediaAccountRepository;
        private readonly ISocialMediaAccountRepository _socialMediaAccountRepository;

        public IntegrationService(
            IIntegrationRepository IntegrationRepository,
            IIntegrationUserRepository IntegrationUserRepository,
            IIntegrationPropertyRepository IntegrationPropertyRepository,
            IUserSocialMediaAccountRepository userSocialMediaAccountRepository,
            IUserIntegrationUserSocialMediaAccountRepository userIntegrationUserSocialMediaAccountRepository,
            ISocialMediaAccountRepository socialMediaAccountRepository)
        {
            _integrationRepository = IntegrationRepository;
            _integrationUserRepository = IntegrationUserRepository;
            _integrationPropertyRepository = IntegrationPropertyRepository;
            _userSocialMediaAccountRepository = userSocialMediaAccountRepository;
            _userIntegrationUserSocialMediaAccountRepository = userIntegrationUserSocialMediaAccountRepository;
            _socialMediaAccountRepository = socialMediaAccountRepository;
        }

        // ══════════════════════════════════════
        //  APPLICATION
        // ══════════════════════════════════════

        public async Task<List<IntegrationResponse>> GetAllIntegrationsAsync()
        {
            var items = await _integrationRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(a => MapToIntegrationResponse(a)).ToList();
        }

        public async Task<PagedResult<IntegrationDetailResponse>> GetIntegrationsPagedAsync(PaginationRequest request)
        {
            var query = _integrationRepository.GetAll(tracking: false)
                .Include(i => i.IntegrationType)
                .AsQueryable();

            // Arama filtresi (integration açıklaması veya type adı)
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(i =>
                    i.IntegrationDescription.ToLower().Contains(searchTerm) ||
                    (i.IntegrationType != null && i.IntegrationType.Name.ToLower().Contains(searchTerm)) ||
                    (i.IntegrationType != null && i.IntegrationType.IntegrationTypeCode.ToLower().Contains(searchTerm)));
            }

            // Toplam kayıt sayısı
            var totalCount = await query.CountAsync();

            // Sıralama
            query = request.SortBy?.ToLowerInvariant() switch
            {
                "description" => request.SortDescending
                    ? query.OrderByDescending(i => i.IntegrationDescription)
                    : query.OrderBy(i => i.IntegrationDescription),
                "type" => request.SortDescending
                    ? query.OrderByDescending(i => i.IntegrationType != null ? i.IntegrationType.Name : "")
                    : query.OrderBy(i => i.IntegrationType != null ? i.IntegrationType.Name : ""),
                "createddate" => request.SortDescending
                    ? query.OrderByDescending(i => i.CreatedDate)
                    : query.OrderBy(i => i.CreatedDate),
                _ => query.OrderByDescending(i => i.CreatedDate)
            };

            // Sayfalama
            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(i => new IntegrationDetailResponse(
                    i.Id,
                    i.IntegrationDescription,
                    i.PhotoUrl,
                    i.IntegrationTypeId,
                    i.IntegrationType != null ? i.IntegrationType.IntegrationTypeCode : null,
                    i.IntegrationType != null ? i.IntegrationType.Name : null,
                    i.CreatedDate,
                    i.UpdatedDate))
                .ToListAsync();

            return PagedResult<IntegrationDetailResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<IntegrationResponse> GetIntegrationByIdAsync(Guid id)
        {
            var app = await _integrationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            return MapToIntegrationResponse(app);
        }

        public async Task<IntegrationResponse> CreateIntegrationAsync(CreateIntegrationRequest request)
        {
            var app = new Integration
            {
                Id = Guid.NewGuid(),
                IntegrationDescription = request.IntegrationDescription,
                PhotoUrl = request.PhotoUrl,
                IntegrationTypeId = request.IntegrationTypeId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationRepository.AddAsync(app);
            await _integrationRepository.SaveChangesAsync();

            return MapToIntegrationResponse(app);
        }

        public async Task UpdateIntegrationAsync(Guid id, UpdateIntegrationRequest request)
        {
            var app = await _integrationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            app.IntegrationDescription = request.IntegrationDescription;
            app.PhotoUrl = request.PhotoUrl;
            app.IntegrationTypeId = request.IntegrationTypeId;
            app.UpdatedDate = DateTime.Now;

            _integrationRepository.Update(app);
            await _integrationRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationAsync(Guid id)
        {
            var app = await _integrationRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            _integrationRepository.Remove(app);
            await _integrationRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  APPLICATION USER
        // ══════════════════════════════════════

        public async Task<List<IntegrationUserResponse>> GetAllIntegrationUsersAsync()
        {
            var items = await _integrationUserRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<PagedResult<IntegrationUserDetailResponse>> GetIntegrationUsersPagedAsync(PaginationRequest request)
        {
            var query = _integrationUserRepository
                .GetWhere(x => x.CompanyId == request.CompanyId, tracking: false)
                .Include(au => au.User)
                .Include(au => au.Integration)
                .AsQueryable();

            // Toplam kayıt sayısı
            var totalCount = await query.CountAsync();

            // Sıralama
            query = request.SortBy?.ToLowerInvariant() switch
            {

                "createddate" => request.SortDescending
                    ? query.OrderByDescending(au => au.CreatedDate)
                    : query.OrderBy(au => au.CreatedDate),
                _ => query.OrderByDescending(au => au.CreatedDate)
            };

            // Sayfalama
            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(au => new IntegrationUserDetailResponse(
                    au.Id,
                    au.IntegrationId,
                    au.Integration != null ? au.Integration.IntegrationDescription : null,
                    au.Integration != null ? au.Integration.PhotoUrl : null,
                    au.UserId,
                    au.User != null ? au.User.Name : null,
                    au.User != null ? au.User.LastName : null,
                    au.User != null ? au.User.Email : null,
                    au.CompanyId,
                    au.Company != null ? au.Company.Name : null,
                    au.IsBlocked,
                    au.CreatedDate,
                    au.UpdatedDate))
                .ToListAsync();

            return PagedResult<IntegrationUserDetailResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<IntegrationUserResponse> GetIntegrationUserByIdAsync(Guid id)
        {
            var au = await _integrationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            return MapToIntegrationUserResponse(au);
        }

        public async Task<List<IntegrationUserResponse>> GetIntegrationUsersByIntegrationIdAsync(Guid IntegrationId)
        {
            var items = await _integrationUserRepository
                .GetWhere(au => au.IntegrationId == IntegrationId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<List<IntegrationUserResponse>> GetIntegrationUsersByUserIdAsync(Guid userId)
        {
            var items = await _integrationUserRepository
                .GetWhere(au => au.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(au => MapToIntegrationUserResponse(au)).ToList();
        }

        public async Task<List<IntegrationUserSummaryResponse>> GetIntegrationUsersByCompanyIdAsync(Guid companyId)
        {
            var items = await _integrationUserRepository
                .GetWhere(au => au.CompanyId == companyId, tracking: false)
                .Include(au => au.Integration)
                .Select(au => new IntegrationUserSummaryResponse(
                    au.Id,
                    au.Integration != null ? au.Integration.PhotoUrl : null,
                    au.Integration != null ? au.Integration.IntegrationDescription : null))
                .ToListAsync();
            return items;
        }

        public async Task<IntegrationUserResponse> CreateIntegrationUserAsync(CreateIntegrationUserRequest request)
        {
            var au = new IntegrationUser
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationUserRepository.AddAsync(au);
            await _integrationUserRepository.SaveChangesAsync();

            return MapToIntegrationUserResponse(au);
        }

        public async Task UpdateIntegrationUserAsync(Guid id, UpdateIntegrationUserRequest request)
        {
            var au = await _integrationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            au.IntegrationId = request.IntegrationId;
            au.UserId = request.UserId;
            au.CompanyId = request.CompanyId;
            au.IsBlocked = request.IsBlocked;
            au.UpdatedDate = DateTime.Now;

            _integrationUserRepository.Update(au);
            await _integrationUserRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationUserAsync(Guid id)
        {
            var au = await _integrationUserRepository.GetByIdAsync(id);
            if (au is null)
                throw AppErrors.ApplicationUserNotFound;

            // Bağımlı kayıtları sil (FK Restrict olduğundan cascade çalışmaz)
            var links = await _userIntegrationUserSocialMediaAccountRepository
                .GetWhere(x => x.IntegrationUserId == id)
                .ToListAsync();

            var userSmaIds = links.Select(x => x.UserSocialMediaAccountId).Distinct().ToList();

            if (links.Count > 0)
                _userIntegrationUserSocialMediaAccountRepository.RemoveRange(links);

            var props = await _integrationPropertyRepository
                .GetWhere(x => x.IntegrationUserId == id)
                .ToListAsync();

            if (props.Count > 0)
                _integrationPropertyRepository.RemoveRange(props);

            _integrationUserRepository.Remove(au);

            // Önce link, property ve IntegrationUser silinmeli (UserSocialMediaAccount'a FK bağımlılığı kaldırılsın)
            await _integrationUserRepository.SaveChangesAsync();

            // UserSocialMediaAccount'ları sadece başka link referansı yoksa sil
            foreach (var userSmaId in userSmaIds)
            {
                var hasOtherLinks = await _userIntegrationUserSocialMediaAccountRepository
                    .GetWhere(x => x.UserSocialMediaAccountId == userSmaId, tracking: false)
                    .AnyAsync();

                if (!hasOtherLinks)
                {
                    var userSma = await _userSocialMediaAccountRepository.GetByIdAsync(userSmaId);
                    if (userSma is not null)
                    {
                        _userSocialMediaAccountRepository.Remove(userSma);
                        await _userSocialMediaAccountRepository.SaveChangesAsync();
                    }
                }
            }
        }

        public async Task DeleteIntegrationUserWithRelationsAsync(DeleteIntegrationUserWithRelationsRequest request)
        {
            var integrationUser = await _integrationUserRepository
                .GetWhere(u => u.Id == request.Id && u.CompanyId == request.CompanyId)
                .Include(u => u.IntegrationProperties)
                .Include(u => u.UserIntegrationUserSocialMediaAccounts)
                .FirstOrDefaultAsync();

            if (integrationUser is null)
                throw AppErrors.ApplicationUserNotFound;

            if (integrationUser.UserIntegrationUserSocialMediaAccounts?.Count > 0)
                _userIntegrationUserSocialMediaAccountRepository.RemoveRange(integrationUser.UserIntegrationUserSocialMediaAccounts);

            if (integrationUser.IntegrationProperties?.Count > 0)
                _integrationPropertyRepository.RemoveRange(integrationUser.IntegrationProperties);

            _integrationUserRepository.Remove(integrationUser);
            await _integrationUserRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  APPLICATION PROPERTY
        // ══════════════════════════════════════

        public async Task<List<IntegrationPropertyResponse>> GetAllIntegrationPropertiesAsync()
        {
            var items = await _integrationPropertyRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<PagedResult<IntegrationPropertyResponse>> GetIntegrationPropertiesPagedAsync(PaginationRequest request)
        {
            var query = _integrationPropertyRepository
                .GetWhere(x => x.CompanyId == request.CompanyId, tracking: false)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => x.Key.ToLower().Contains(searchTerm) || (x.Value != null && x.Value.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "key" => request.SortDescending ? query.OrderByDescending(x => x.Key) : query.OrderBy(x => x.Key),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => new IntegrationPropertyResponse(
                    x.Id,
                    x.UserId,
                    x.IntegrationUserId,
                    x.CompanyId,
                    x.Key,
                    x.Value,
                    x.IsBlocked,
                    x.CreatedDate,
                    x.UpdatedDate))
                .ToListAsync();

            return PagedResult<IntegrationPropertyResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<PagedResult<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationUserPagedAsync(Guid integrationUserId, PaginationRequest request)
        {
            var query = _integrationPropertyRepository
                .GetWhere(x => x.CompanyId == request.CompanyId && x.IntegrationUserId == integrationUserId, tracking: false)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(x => x.Key.ToLower().Contains(searchTerm) || (x.Value != null && x.Value.ToLower().Contains(searchTerm)));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "key" => request.SortDescending ? query.OrderByDescending(x => x.Key) : query.OrderBy(x => x.Key),
                "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(x => new IntegrationPropertyResponse(
                    x.Id,
                    x.UserId,
                    x.IntegrationUserId,
                    x.CompanyId,
                    x.Key,
                    x.Value,
                    x.IsBlocked,
                    x.CreatedDate,
                    x.UpdatedDate))
                .ToListAsync();

            return PagedResult<IntegrationPropertyResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
        }

        public async Task<IntegrationPropertyResponse> GetIntegrationPropertyByIdAsync(Guid id)
        {
            var ap = await _integrationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            return MapToIntegrationPropertyResponse(ap);
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByIntegrationUserIdAsync(Guid integrationUserId)
        {
            var items = await _integrationPropertyRepository
                .GetWhere(ap => ap.IntegrationUserId == integrationUserId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByUserIdAsync(Guid userId)
        {
            var items = await _integrationPropertyRepository
                .GetWhere(ap => ap.UserId == userId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<List<IntegrationPropertyResponse>> GetIntegrationPropertiesByCompanyIdAsync(Guid companyId)
        {
            var items = await _integrationPropertyRepository
                .GetWhere(ap => ap.CompanyId == companyId, tracking: false)
                .ToListAsync();
            return items.Select(ap => MapToIntegrationPropertyResponse(ap)).ToList();
        }

        public async Task<IntegrationPropertyResponse> CreateIntegrationPropertyAsync(CreateIntegrationPropertyRequest request)
        {
            var ap = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = request.IntegrationUserId,
                CompanyId = request.CompanyId,
                Key = request.Key,
                Value = request.Value,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationPropertyRepository.AddAsync(ap);
            await _integrationPropertyRepository.SaveChangesAsync();

            return MapToIntegrationPropertyResponse(ap);
        }

        public async Task UpdateIntegrationPropertyAsync(Guid id, UpdateIntegrationPropertyRequest request)
        {
            var ap = await _integrationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            ap.UserId = request.UserId;
            ap.IntegrationUserId = request.IntegrationUserId;
            ap.CompanyId = request.CompanyId;
            ap.Key = request.Key;
            ap.Value = request.Value;
            ap.IsBlocked = request.IsBlocked;
            ap.UpdatedDate = DateTime.Now;

            _integrationPropertyRepository.Update(ap);
            await _integrationPropertyRepository.SaveChangesAsync();
        }

        public async Task DeleteIntegrationPropertyAsync(Guid id)
        {
            var ap = await _integrationPropertyRepository.GetByIdAsync(id);
            if (ap is null)
                throw AppErrors.ApplicationPropertyNotFound;

            _integrationPropertyRepository.Remove(ap);
            await _integrationPropertyRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════
        //  TICIMAX BAĞLANTI
        // ══════════════════════════════════════

        /// <summary>
        /// Ticimax entegrasyonu için IntegrationUser ve IntegrationProperties (Xml_Url, Web_Servis_Kodu, Alan_Adı) oluşturur.
        /// </summary>
        public async Task<ConnectTicimaxResponse> ConnectTicimaxAsync(ConnectTicimaxRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            // 1. IntegrationUser oluştur
            var integrationUser = new IntegrationUser
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationUserRepository.AddAsync(integrationUser);
            await _integrationUserRepository.SaveChangesAsync();

            // 2. IntegrationProperties oluştur (Xml_Url, Web_Servis_Kodu, Alan_Adı)
            var xmlUrlProperty = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = integrationUser.Id,
                CompanyId = request.CompanyId,
                Key = IntegrationConstants.IntegrationPropertyKey.XmlUrl.ToKey(),
                Value = request.XmlUrl,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            var webServisKoduProperty = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = integrationUser.Id,
                CompanyId = request.CompanyId,
                Key = IntegrationConstants.IntegrationPropertyKey.WebServisKodu.ToKey(),
                Value = request.WebServisKodu,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            var alanAdiProperty = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = integrationUser.Id,
                CompanyId = request.CompanyId,
                Key = IntegrationConstants.IntegrationPropertyKey.AlanAdi.ToKey(),
                Value = request.Site,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationPropertyRepository.AddRangeAsync(new[] { xmlUrlProperty, webServisKoduProperty, alanAdiProperty });
            await _integrationPropertyRepository.SaveChangesAsync();

            return new ConnectTicimaxResponse(
                integrationUser.Id,
                xmlUrlProperty.Id,
                webServisKoduProperty.Id,
                alanAdiProperty.Id);
        }

        /// <summary>
        /// Update Ticimax IntegrationProperties for given IntegrationUserId.
        /// Updates or creates IntegrationProperties: Xml_Url, Web_Servis_Kodu, Alan_Adı, Kargo_Firma_Id.
        /// </summary>
        public async Task UpdateTicimaxAsync(UpdateTicimaxRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            // Verify integration user exists and matches integration id
            var integrationUser = await _integrationUserRepository.GetByIdAsync(request.IntegrationUserId);
            if (integrationUser is null || integrationUser.IntegrationId != request.IntegrationId || integrationUser.CompanyId != request.CompanyId)
                throw new InvalidOperationException("Integration user bulunamadı veya IntegrationId/CompanyId eşleşmiyor.");

            // Update or create IntegrationProperties
            var keysToUpdate = new Dictionary<string, string?>
            {
                [IntegrationConstants.IntegrationPropertyKey.XmlUrl.ToKey()] = request.XmlUrl,
                [IntegrationConstants.IntegrationPropertyKey.WebServisKodu.ToKey()] = request.WebServisKodu,
                [IntegrationConstants.IntegrationPropertyKey.AlanAdi.ToKey()] = request.Site,
                [IntegrationConstants.IntegrationPropertyKey.KargoFirmaId.ToKey()] = request.kargoId
            };

            foreach (var kvp in keysToUpdate)
            {
                if (kvp.Value is null)
                    continue;

                var prop = await _integrationPropertyRepository
                    .GetWhere(p => p.IntegrationUserId == request.IntegrationUserId && p.CompanyId == request.CompanyId && p.Key == kvp.Key, tracking: true)
                    .FirstOrDefaultAsync();

                if (prop is not null)
                {
                    prop.Value = kvp.Value;
                    prop.UserId = request.UserId;
                    prop.UpdatedDate = DateTime.Now;
                    _integrationPropertyRepository.Update(prop);
                }
                else
                {
                    var newProp = new IntegrationProperty
                    {
                        Id = Guid.NewGuid(),
                        UserId = request.UserId,
                        IntegrationUserId = request.IntegrationUserId,
                        CompanyId = request.CompanyId,
                        Key = kvp.Key,
                        Value = kvp.Value,
                        IsBlocked = false,
                        CreatedDate = DateTime.Now,
                        UpdatedDate = DateTime.Now
                    };

                    await _integrationPropertyRepository.AddAsync(newProp);
                }

                await _integrationPropertyRepository.SaveChangesAsync();
            }
        }

        // ══════════════════════════════════════
        //  TRENDYOL BAĞLANTI
        // ══════════════════════════════════════

        /// <summary>
        /// Trendyol entegrasyonu için IntegrationUser, UserSocialMediaAccount, UserIntegrationUserSocialMediaAccount
        /// ve IntegrationProperties (SupplierId, ApiKey, ApiSecret) oluşturur.
        /// </summary>
        public async Task<ConnectTrendyolResponse> ConnectTrendyolAsync(ConnectTrendyolRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            // Trendyol SocialMediaAccount'u bul veya oluştur
            const string trendyolPlatformName = "Trendyol";
            var socialMediaAccount = await _socialMediaAccountRepository
                .GetWhere(s => s.Name == trendyolPlatformName, tracking: false)
                .FirstOrDefaultAsync();

            if (socialMediaAccount is null)
            {
                socialMediaAccount = new SocialMediaAccount
                {
                    Id = Guid.NewGuid(),
                    Name = trendyolPlatformName,
                    PhotoUrl = string.Empty,
                    IsBlocked = false,
                    CreatedDate = DateTime.Now,
                    UpdatedDate = DateTime.Now
                };

                await _socialMediaAccountRepository.AddAsync(socialMediaAccount);
                await _socialMediaAccountRepository.SaveChangesAsync();
            }

            // 1. IntegrationUser oluştur
            var integrationUser = new IntegrationUser
            {
                Id = Guid.NewGuid(),
                IntegrationId = request.IntegrationId,
                UserId = request.UserId,
                CompanyId = request.CompanyId,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationUserRepository.AddAsync(integrationUser);
            await _integrationUserRepository.SaveChangesAsync();

            // 2. UserSocialMediaAccount bul veya oluştur (UQ: SocialMediaAccountId + CompanyId)
            var userSocialMediaAccount = await _userSocialMediaAccountRepository
                .GetWhere(x => x.SocialMediaAccountId == socialMediaAccount.Id && x.CompanyId == request.CompanyId)
                .FirstOrDefaultAsync();

            if (userSocialMediaAccount is null)
            {
                userSocialMediaAccount = new UserSocialMediaAccount
                {
                    Id = Guid.NewGuid(),
                    CompanyId = request.CompanyId,
                    UserId = request.UserId,
                    SocialMediaAccountId = socialMediaAccount.Id,
                    IsBlocked = false,
                    CreatedDate = DateTime.Now,
                    UpdatedDate = DateTime.Now
                };

                await _userSocialMediaAccountRepository.AddAsync(userSocialMediaAccount);
                await _userSocialMediaAccountRepository.SaveChangesAsync();
            }

            // 3. UserIntegrationUserSocialMediaAccount ile bağla
            var link = new UserIntegrationUserSocialMediaAccount
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                IntegrationUserId = integrationUser.Id,
                UserSocialMediaAccountId = userSocialMediaAccount.Id,
                UserId = request.UserId,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _userIntegrationUserSocialMediaAccountRepository.AddAsync(link);
            await _userIntegrationUserSocialMediaAccountRepository.SaveChangesAsync();

            // 4. IntegrationProperties oluştur (SupplierId, ApiKey, ApiSecret)
            var supplierIdProperty = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = integrationUser.Id,
                CompanyId = request.CompanyId,
                Key = IntegrationConstants.IntegrationPropertyKey.TrendyolSupplierId.ToKey(),
                Value = request.SupplierId,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            var apiKeyProperty = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = integrationUser.Id,
                CompanyId = request.CompanyId,
                Key = IntegrationConstants.IntegrationPropertyKey.TrendyolApiKey.ToKey(),
                Value = request.ApiKey,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            var apiSecretProperty = new IntegrationProperty
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                IntegrationUserId = integrationUser.Id,
                CompanyId = request.CompanyId,
                Key = IntegrationConstants.IntegrationPropertyKey.TrendyolApiSecret.ToKey(),
                Value = request.ApiSecret,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _integrationPropertyRepository.AddRangeAsync(new[] { supplierIdProperty, apiKeyProperty, apiSecretProperty });
            await _integrationPropertyRepository.SaveChangesAsync();

            return new ConnectTrendyolResponse(
                integrationUser.Id,
                userSocialMediaAccount.Id,
                link.Id,
                supplierIdProperty.Id,
                apiKeyProperty.Id,
                apiSecretProperty.Id);
        }

        // ══════════════════════════════════════
        //  MAPPING
        // ══════════════════════════════════════

        private static IntegrationResponse MapToIntegrationResponse(Integration a)
        {
            return new IntegrationResponse(a.Id, a.IntegrationDescription, a.PhotoUrl, a.IntegrationTypeId, a.CreatedDate, a.UpdatedDate);
        }

        private static IntegrationUserResponse MapToIntegrationUserResponse(IntegrationUser au)
        {
            return new IntegrationUserResponse(au.Id, au.IntegrationId, au.UserId, au.CompanyId, au.IsBlocked, au.CreatedDate, au.UpdatedDate);
        }

        private static IntegrationPropertyResponse MapToIntegrationPropertyResponse(IntegrationProperty ap)
        {
            return new IntegrationPropertyResponse(ap.Id, ap.UserId, ap.IntegrationUserId, ap.CompanyId, ap.Key, ap.Value, ap.IsBlocked, ap.CreatedDate, ap.UpdatedDate);
        }
    }
}
