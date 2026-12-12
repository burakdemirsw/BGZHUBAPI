using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Apps;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Uygulama ve Uygulama-Kullanıcı yönetimi; login sırasındaki uygulama erişim kontrolü de buradadır.
    /// </summary>
    public class AppService : IAppService
    {
        private readonly IAppRepository _appRepository;
        private readonly IAppUserRepository _appUserRepository;
        private readonly IUserRepository _userRepository;

        public AppService(IAppRepository appRepository, IAppUserRepository appUserRepository, IUserRepository userRepository)
        {
            _appRepository = appRepository;
            _appUserRepository = appUserRepository;
            _userRepository = userRepository;
        }

        // ══════════════════════════════════════════════════════════════
        // Applications
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// Tüm uygulamaları koda göre sıralı getirir.
        /// </summary>
        public async Task<List<AppResponse>> GetAllAsync()
        {
            var apps = await _appRepository.GetAll(tracking: false)
                .OrderBy(a => a.Code)
                .ToListAsync();
            return apps.Select(MapToResponse).ToList();
        }

        /// <summary>
        /// Id'ye göre uygulama getirir.
        /// </summary>
        public async Task<AppResponse> GetByIdAsync(Guid id)
        {
            var app = await _appRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            return MapToResponse(app);
        }

        /// <summary>
        /// Yeni uygulama oluşturur; kod büyük harfe çevrilir ve tekil olmalıdır.
        /// </summary>
        public async Task<AppResponse> CreateAsync(CreateAppRequest request)
        {
            var code = NormalizeCode(request.Code);
            if (string.IsNullOrEmpty(code) || string.IsNullOrWhiteSpace(request.Name))
                throw new InvalidOperationException("Uygulama kodu ve adı zorunludur.");

            var exists = await _appRepository.GetWhere(a => a.Code == code, tracking: false).AnyAsync();
            if (exists)
                throw AppErrors.ApplicationCodeAlreadyExists;

            var now = DateTime.Now;
            var app = new App
            {
                Id = Guid.NewGuid(),
                Code = code,
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                IsActive = request.IsActive,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _appRepository.AddAsync(app);
            await _appRepository.SaveChangesAsync();

            return MapToResponse(app);
        }

        /// <summary>
        /// Uygulamanın adını, açıklamasını ve aktifliğini günceller.
        /// </summary>
        public async Task UpdateAsync(Guid id, UpdateAppRequest request)
        {
            var app = await _appRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            if (string.IsNullOrWhiteSpace(request.Name))
                throw new InvalidOperationException("Uygulama adı zorunludur.");

            app.Name = request.Name.Trim();
            app.Description = request.Description?.Trim();
            app.IsActive = request.IsActive;
            app.UpdatedDate = DateTime.Now;

            _appRepository.Update(app);
            await _appRepository.SaveChangesAsync();
        }

        /// <summary>
        /// Uygulamayı siler; bağlı kullanıcısı varsa silinmez (önce pasife alınmalı veya bağlar kaldırılmalı).
        /// </summary>
        public async Task DeleteAsync(Guid id)
        {
            var app = await _appRepository.GetByIdAsync(id);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            var hasUsers = await _appUserRepository.GetWhere(au => au.ApplicationId == id, tracking: false).AnyAsync();
            if (hasUsers)
                throw AppErrors.ApplicationHasUsers;

            _appRepository.Remove(app);
            await _appRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════
        // ApplicationUsers
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// Uygulamaya bağlı tüm kullanıcıları getirir.
        /// </summary>
        public async Task<List<AppUserResponse>> GetUsersByApplicationIdAsync(Guid applicationId)
        {
            var items = await _appUserRepository
                .GetWhere(au => au.ApplicationId == applicationId, tracking: false)
                .Include(au => au.Application)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        /// <summary>
        /// Kullanıcının bağlı olduğu tüm uygulamaları getirir.
        /// </summary>
        public async Task<List<AppUserResponse>> GetApplicationsByUserIdAsync(Guid userId)
        {
            var items = await _appUserRepository
                .GetWhere(au => au.UserId == userId, tracking: false)
                .Include(au => au.Application)
                .ToListAsync();
            return items.Select(MapToResponse).ToList();
        }

        /// <summary>
        /// Id'ye göre uygulama-kullanıcı bağını getirir.
        /// </summary>
        public async Task<AppUserResponse> GetAppUserByIdAsync(Guid id)
        {
            var appUser = await _appUserRepository
                .GetWhere(au => au.Id == id, tracking: false)
                .Include(au => au.Application)
                .FirstOrDefaultAsync();
            if (appUser is null)
                throw AppErrors.ApplicationUserNotFound;

            return MapToResponse(appUser);
        }

        /// <summary>
        /// Kullanıcıyı uygulamaya bağlar; aynı bağ ikinci kez açılmaz.
        /// </summary>
        public async Task<AppUserResponse> CreateAppUserAsync(CreateAppUserRequest request)
        {
            var app = await _appRepository.GetByIdAsync(request.ApplicationId);
            if (app is null)
                throw AppErrors.ApplicationNotFound;

            var user = await _userRepository.GetByIdAsync(request.UserId);
            if (user is null)
                throw AppErrors.UserNotFound;

            var exists = await _appUserRepository
                .GetWhere(au => au.ApplicationId == request.ApplicationId && au.UserId == request.UserId, tracking: false)
                .AnyAsync();
            if (exists)
                throw AppErrors.ApplicationUserAlreadyExists;

            var now = DateTime.Now;
            var appUser = new AppUser
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                UserId = request.UserId,
                IsActive = request.IsActive,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _appUserRepository.AddAsync(appUser);
            await _appUserRepository.SaveChangesAsync();

            appUser.Application = app;
            return MapToResponse(appUser);
        }

        /// <summary>
        /// Bağın aktifliğini günceller; pasif bağ ile o uygulamaya giriş yapılamaz.
        /// </summary>
        public async Task UpdateAppUserAsync(Guid id, UpdateAppUserRequest request)
        {
            var appUser = await _appUserRepository.GetByIdAsync(id);
            if (appUser is null)
                throw AppErrors.ApplicationUserNotFound;

            appUser.IsActive = request.IsActive;
            appUser.UpdatedDate = DateTime.Now;

            _appUserRepository.Update(appUser);
            await _appUserRepository.SaveChangesAsync();
        }

        /// <summary>
        /// Kullanıcının uygulama bağını siler.
        /// </summary>
        public async Task DeleteAppUserAsync(Guid id)
        {
            var appUser = await _appUserRepository.GetByIdAsync(id);
            if (appUser is null)
                throw AppErrors.ApplicationUserNotFound;

            _appUserRepository.Remove(appUser);
            await _appUserRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task LinkUserToActiveApplicationsAsync(Guid userId)
        {
            // Pasife alınmış bağ da atlanır: Sistem Yöneticisi'nin kullanıcıya kapattığı uygulama yeniden açılmaz.
            var linkedApplicationIds = await _appUserRepository
                .GetWhere(au => au.UserId == userId, tracking: false)
                .Select(au => au.ApplicationId)
                .ToListAsync();

            var applicationIds = await _appRepository
                .GetWhere(a => a.IsActive && !linkedApplicationIds.Contains(a.Id), tracking: false)
                .Select(a => a.Id)
                .ToListAsync();

            if (applicationIds.Count == 0)
                return;

            var now = DateTime.Now;
            await _appUserRepository.AddRangeAsync(applicationIds.Select(applicationId => new AppUser
            {
                Id = Guid.NewGuid(),
                ApplicationId = applicationId,
                UserId = userId,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            }));
            await _appUserRepository.SaveChangesAsync();
        }

        /// <inheritdoc />
        public async Task<Guid> GetActiveApplicationIdAsync(string applicationCode)
        {
            var code = NormalizeCode(applicationCode);
            if (string.IsNullOrEmpty(code))
                throw AppErrors.InvalidApplication;

            var app = await _appRepository.GetSingleAsync(a => a.Code == code && a.IsActive, tracking: false);
            if (app is null)
                throw AppErrors.InvalidApplication;

            return app.Id;
        }

        /// <inheritdoc />
        public async Task EnsureUserCanAccessAsync(Guid userId, string applicationCode)
        {
            var applicationId = await GetActiveApplicationIdAsync(applicationCode);

            var hasAccess = await _appUserRepository
                .GetWhere(au => au.ApplicationId == applicationId && au.UserId == userId && au.IsActive, tracking: false)
                .AnyAsync();
            if (!hasAccess)
                throw AppErrors.ApplicationAccessDenied;
        }

        private static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

        private static AppResponse MapToResponse(App app)
        {
            return new AppResponse(app.Id, app.Code, app.Name, app.Description, app.IsActive, app.CreatedDate, app.UpdatedDate);
        }

        private static AppUserResponse MapToResponse(AppUser appUser)
        {
            return new AppUserResponse(
                appUser.Id,
                appUser.ApplicationId,
                appUser.Application?.Code ?? string.Empty,
                appUser.Application?.Name ?? string.Empty,
                appUser.UserId,
                appUser.IsActive,
                appUser.CreatedDate,
                appUser.UpdatedDate);
        }
    }
}
