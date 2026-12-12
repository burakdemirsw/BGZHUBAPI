using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.MailSetting;
using Application.DTOs.User;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly IMailSettingService _mailSettingService;
        private readonly IMailSettingRepository _mailSettingRepository;
        private readonly IEmailTemplateService _emailTemplateService;
        private readonly ClientAppSettings _clientAppSettings;
        private readonly IRoleUserRepository _roleUserRepository;
        private readonly IAppUserRepository _appUserRepository;
        private readonly IUserCompanyRepository _userCompanyRepository;
        private readonly ICompanyAccessService _companyAccessService;

        public UserService(
            IUserRepository userRepository,
            IMailSettingService mailSettingService,
            IMailSettingRepository mailSettingRepository,
            IEmailTemplateService emailTemplateService,
            IOptions<ClientAppSettings> clientAppSettings,
            IRoleUserRepository roleUserRepository,
            IAppUserRepository appUserRepository,
            IUserCompanyRepository userCompanyRepository,
            ICompanyAccessService companyAccessService)
        {
            _companyAccessService = companyAccessService;
            _userRepository = userRepository;
            _mailSettingService = mailSettingService;
            _mailSettingRepository = mailSettingRepository;
            _emailTemplateService = emailTemplateService;
            _clientAppSettings = clientAppSettings.Value;
            _roleUserRepository = roleUserRepository;
            _appUserRepository = appUserRepository;
            _userCompanyRepository = userCompanyRepository;
        }

        public async Task<(List<UserResponse> Items, int TotalCount)> GetAllAsync(int page, int pageSize, Guid? companyId = null)
        {
            var query = _userRepository.GetAll(tracking: false);

            if (companyId.HasValue)
                query = query.Where(u => u.CompanyId == companyId.Value);

            var totalCount = await query.CountAsync();

            var users = await query
                .OrderByDescending(u => u.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var items = users.Select(u => MapToResponse(u)).ToList();

            return (items, totalCount);
        }

        public async Task<UserResponse> GetByIdAsync(Guid id)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user is null)
                throw AppErrors.UserNotFound;

            return MapToResponse(user);
        }

        public async Task<UserResponse> GetByEmailAsync(string email)
        {
            var user = await _userRepository.GetSingleAsync(u => u.Email == email, tracking: false);
            if (user is null)
                throw AppErrors.UserNotFound;

            return MapToResponse(user);
        }

        public async Task<UserResponse> CreateAsync(CreateUserRequest request)
        {
            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                LastName = request.LastName,
                Email = request.Email,
                Password = request.Password,
                PasswordHashed = request.Password, // TODO: Hash the password
                Gender = request.Gender,
                LastLoginDate = DateTime.Now,
                RefreshToken = string.Empty,
                RefreshTokenEndDate = DateTime.Now,
                IsBlocked = false,
                IsMailConfirmed = false,
                PhotoUrl = request.PhotoUrl,
                PhoneNumber = request.PhoneNumber,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();

            return MapToResponse(user);
        }

        public async Task UpdateAsync(Guid id, UpdateUserRequest request)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user is null)
                throw AppErrors.UserNotFound;

            user.Name = request.Name;
            user.LastName = request.LastName;
            user.Gender = request.Gender;
            user.IsBlocked = request.IsBlocked;
            user.PhotoUrl = request.PhotoUrl;
            user.PhoneNumber = request.PhoneNumber;
            user.UpdatedDate = DateTime.Now;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user is null)
                throw AppErrors.UserNotFound;

            await RemoveUserAsync(user);
        }

        /// <summary>
        /// Kullanıcıyı siler: personel yalnız kendi şirketindekini, Sistem Yöneticisi her şirketinkini
        /// (<see cref="ICompanyAccessService.EnsureCanAccessUserAsync"/>); kişi kendini silemez.
        /// </summary>
        public async Task DeleteCompanyUserAsync(Guid id, Guid requestedByUserId)
        {
            if (id == requestedByUserId)
                throw AppErrors.UserCannotDeleteSelf;

            await _companyAccessService.EnsureCanAccessUserAsync(requestedByUserId, id);

            var user = await _userRepository.GetSingleAsync(u => u.Id == id, tracking: true)
                ?? throw AppErrors.UserNotFound;

            await RemoveUserAsync(user);
        }

        /// <summary>
        /// Kullanıcıyı üyelik kayıtlarıyla (rol, uygulama, fatura bilgisi) birlikte siler. Bu tablolar kullanıcıya
        /// Restrict FK verdiği için önce onlar silinir; hepsi tek SaveChanges'ta (tek transaction) gider. Mesaj,
        /// konuşma, talep gibi geçmiş kayıtlar silinmez: varsa DB silmeyi reddeder, işlem geri alınır ve
        /// <c>AppErrors.UserHasRelatedRecords</c> döner.
        /// </summary>
        private async Task RemoveUserAsync(User user)
        {
            _roleUserRepository.RemoveRange(
                await _roleUserRepository.GetWhere(x => x.UserId == user.Id).ToListAsync());
            _appUserRepository.RemoveRange(
                await _appUserRepository.GetWhere(x => x.UserId == user.Id).ToListAsync());
            _userCompanyRepository.RemoveRange(
                await _userCompanyRepository.GetWhere(x => x.UserId == user.Id).ToListAsync());
            _userRepository.Remove(user);

            try
            {
                await _userRepository.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                throw AppErrors.UserHasRelatedRecords;
            }
        }

        /// <summary>
        /// Kullanıcıya e-posta onay maili gönderir.
        /// </summary>
        public async Task SendConfirmMailToUserAsync(Guid userId)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user is null)
                throw AppErrors.UserNotFound;

            if ((bool)user.IsMailConfirmed)
                throw AppErrors.UserMailAlreadyConfirmed;

            var token = Guid.NewGuid().ToString("N");
            user.MailConfirmToken = token;
            user.MailConfirmTokenExpiry = DateTime.Now.AddHours(24);
            user.UpdatedDate = DateTime.Now;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();

            var mailSetting = await _mailSettingRepository
                .GetSingleAsync(ms => ms.IsFirst && !ms.IsBlocked, tracking: false);
            if (mailSetting is null)
                throw AppErrors.MailSettingNotFound;

            var confirmLink = _clientAppSettings.BuildUrl($"auth/confirm-mail?userId={user.Id}&token={token}");
            var body = await _emailTemplateService.GetRenderedTemplateAsync(
                EmailTemplateType.MailConfirm,
                new Dictionary<string, string>
                {
                    ["UserName"] = user.Name,
                    ["Email"] = user.Email,
                    ["Token"] = token,
                    ["ConfirmLink"] = confirmLink
                });

            var mailRequest = new SendMailRequest(
                MailSettingId: mailSetting.Id,
                To: user.Email,
                Subject: "E-posta Onayı",
                Body: body,
                IsHtml: true);

            var result = await _mailSettingService.SendMailAsync(mailRequest);
            if (!result.IsSent)
                throw AppErrors.MailConfirmSendFailed;
        }

        /// <summary>
        /// Kullanıcının e-postasını token ile onaylar.
        /// </summary>
        public async Task ConfirmUserMailAsync(Guid userId, string token)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user is null)
                throw AppErrors.UserNotFound;

            if ((bool)user.IsMailConfirmed)
                throw AppErrors.UserMailAlreadyConfirmed;

            if (user.MailConfirmToken != token
                || user.MailConfirmTokenExpiry is null
                || user.MailConfirmTokenExpiry < DateTime.Now)
                throw AppErrors.UserMailConfirmTokenInvalid;

            user.IsMailConfirmed = true;
            user.MailConfirmToken = null;
            user.MailConfirmTokenExpiry = null;
            user.UpdatedDate = DateTime.Now;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();
        }

        private static UserResponse MapToResponse(User u)
        {
            return new UserResponse(
                u.Id, u.Name, u.LastName, u.Email, u.Gender,
                u.LastLoginDate, u.IsBlocked, u.IsMailConfirmed,
                u.PhotoUrl, u.PhoneNumber,
                u.CreatedDate, u.UpdatedDate);
        }
    }
}
