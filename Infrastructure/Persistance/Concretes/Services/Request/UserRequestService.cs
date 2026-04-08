using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.MailSetting;
using Application.DTOs.UserRequest;
using Application.DTOs.UserRequestMessage;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class UserRequestService : IUserRequestService
    {
        private readonly IUserRequestRepository _userRequestRepository;
        private readonly IUserRequestMessageRepository _userRequestMessageRepository;
        private readonly IRequestStatusRepository _requestStatusRepository;
        private readonly IRequestPriorityRepository _requestPriorityRepository;
        private readonly IRoleUserRepository _roleUserRepository;
        private readonly IMailSettingService _mailSettingService;

        public UserRequestService(
            IUserRequestRepository userRequestRepository,
            IUserRequestMessageRepository userRequestMessageRepository,
            IRequestStatusRepository requestStatusRepository,
            IRequestPriorityRepository requestPriorityRepository,
            IRoleUserRepository roleUserRepository,
            IMailSettingService mailSettingService)
        {
            _userRequestRepository = userRequestRepository;
            _userRequestMessageRepository = userRequestMessageRepository;
            _requestStatusRepository = requestStatusRepository;
            _requestPriorityRepository = requestPriorityRepository;
            _roleUserRepository = roleUserRepository;
            _mailSettingService = mailSettingService;
        }

        // ══════════════════════════════════════════════════════════════════════
        // UserRequest CRUD
        // ══════════════════════════════════════════════════════════════════════

        public async Task<PagedResult<UserRequestResponse>> GetPagedAsync(PaginationRequest request)
        {
            IQueryable<UserRequest> query = _userRequestRepository
                .GetWhere(r => r.User.CompanyId == request.CompanyId, tracking: false)
                .Include(r => r.Category)
                .Include(r => r.Status)
                .Include(r => r.Priority)
                .Include(r => r.User)
                .Include(r => r.AssignedUser);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(r =>
                    r.Subject.ToLower().Contains(searchTerm) ||
                    (r.Description != null && r.Description.ToLower().Contains(searchTerm)) ||
                    r.RequestNo.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "subject" => request.SortDescending ? query.OrderByDescending(r => r.Subject) : query.OrderBy(r => r.Subject),
                "requestno" => request.SortDescending ? query.OrderByDescending(r => r.RequestNo) : query.OrderBy(r => r.RequestNo),
                "createddate" => request.SortDescending ? query.OrderByDescending(r => r.CreatedDate) : query.OrderBy(r => r.CreatedDate),
                _ => query.OrderByDescending(r => r.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<UserRequestResponse>.Create(
                items.Select(r => MapToResponse(r)).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<PagedResult<UserRequestResponse>> GetAllPagedAsync(AdminPaginationRequest request)
        {
            IQueryable<UserRequest> query = _userRequestRepository
                .GetAll(tracking: false)
                .Include(r => r.Category)
                .Include(r => r.Status)
                .Include(r => r.Priority)
                .Include(r => r.User)
                .Include(r => r.AssignedUser);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();
                query = query.Where(r =>
                    r.Subject.ToLower().Contains(searchTerm) ||
                    (r.Description != null && r.Description.ToLower().Contains(searchTerm)) ||
                    r.RequestNo.ToLower().Contains(searchTerm));
            }

            var totalCount = await query.CountAsync();

            query = request.SortBy?.ToLowerInvariant() switch
            {
                "subject" => request.SortDescending ? query.OrderByDescending(r => r.Subject) : query.OrderBy(r => r.Subject),
                "requestno" => request.SortDescending ? query.OrderByDescending(r => r.RequestNo) : query.OrderBy(r => r.RequestNo),
                "createddate" => request.SortDescending ? query.OrderByDescending(r => r.CreatedDate) : query.OrderBy(r => r.CreatedDate),
                _ => query.OrderByDescending(r => r.CreatedDate)
            };

            var items = await query
                .Skip((request.PageNumber - 1) * request.PageSize)
                .Take(request.PageSize)
                .ToListAsync();

            return PagedResult<UserRequestResponse>.Create(
                items.Select(r => MapToResponse(r)).ToList(),
                request.PageNumber,
                request.PageSize,
                totalCount);
        }

        public async Task<UserRequestResponse> GetByIdAsync(Guid id)
        {
            var request = await _userRequestRepository
                .GetWhere(r => r.Id == id, tracking: false)
                .Include(r => r.Category)
                .Include(r => r.Status)
                .Include(r => r.Priority)
                .Include(r => r.User)
                .Include(r => r.AssignedUser)
                .FirstOrDefaultAsync();

            if (request is null)
                throw AppErrors.UserRequestNotFound;

            return MapToResponse(request);
        }

        public async Task<List<UserRequestResponse>> GetByUserIdAsync(Guid userId)
        {
            var requests = await _userRequestRepository
                .GetWhere(r => r.UserId == userId, tracking: false)
                .Include(r => r.Category)
                .Include(r => r.Status)
                .Include(r => r.Priority)
                .Include(r => r.User)
                .Include(r => r.AssignedUser)
                .OrderByDescending(r => r.CreatedDate)
                .ToListAsync();

            return requests.Select(r => MapToResponse(r)).ToList();
        }

        public async Task<List<UserRequestResponse>> GetByAssignedUserIdAsync(Guid assignedUserId)
        {
            var requests = await _userRequestRepository
                .GetWhere(r => r.AssignedUserId == assignedUserId, tracking: false)
                .Include(r => r.Category)
                .Include(r => r.Status)
                .Include(r => r.Priority)
                .Include(r => r.User)
                .Include(r => r.AssignedUser)
                .OrderByDescending(r => r.CreatedDate)
                .ToListAsync();

            return requests.Select(r => MapToResponse(r)).ToList();
        }

        public async Task<List<UserRequestResponse>> GetByStatusIdAsync(Guid statusId)
        {
            var requests = await _userRequestRepository
                .GetWhere(r => r.StatusId == statusId, tracking: false)
                .Include(r => r.Category)
                .Include(r => r.Status)
                .Include(r => r.Priority)
                .Include(r => r.User)
                .Include(r => r.AssignedUser)
                .OrderByDescending(r => r.CreatedDate)
                .ToListAsync();

            return requests.Select(r => MapToResponse(r)).ToList();
        }

        public async Task<UserRequestResponse> CreateAsync(CreateUserRequestRequest request)
        {
            var requestNo = await GenerateRequestNoAsync();
            // İlk status'ü (örn: "Açık" veya "Yeni") bulalım
            var defaultStatus = await _requestStatusRepository
                .GetAll(tracking: false)
                .FirstOrDefaultAsync(s => !s.IsBlocked);

            if (defaultStatus is null)
                throw new AppException("REQUEST_001", "Varsayılan talep durumu bulunamadı.", 500);

            var defaultPriority = await _requestPriorityRepository
                .GetWhere(p => p.IsDefault && !p.IsBlocked, tracking: false)
                .FirstOrDefaultAsync();

            if (defaultPriority is null)
                throw new AppException("REQUEST_002", "Varsayılan talep önceliği bulunamadı.", 500);

            var userRequest = new UserRequest
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                AssignedUserId = null,
                CategoryId = request.CategoryId,
                StatusId = defaultStatus.Id,
                PriorityId = defaultPriority.Id,
                RequestNo = requestNo,
                Subject = request.Subject,
                Description = request.Description,
                ClosedDate = null,
                IsClosed = false,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _userRequestRepository.AddAsync(userRequest);
            await _userRequestRepository.SaveChangesAsync();

            var response = await GetByIdAsync(userRequest.Id);

            await SendRequestReceivedMailAsync(response);

            return response;
        }

        public async Task UpdateAsync(Guid id, UpdateUserRequestRequest request)
        {
            var userRequest = await _userRequestRepository.GetByIdAsync(id);
            if (userRequest is null)
                throw AppErrors.UserRequestNotFound;

            userRequest.AssignedUserId = request.AssignedUserId;
            userRequest.CategoryId = request.CategoryId;
            userRequest.StatusId = request.StatusId;
            userRequest.PriorityId = request.PriorityId;
            userRequest.Subject = request.Subject;
            userRequest.Description = request.Description;
            userRequest.IsBlocked = request.IsBlocked;
            userRequest.UpdatedDate = DateTime.Now;

            _userRequestRepository.Update(userRequest);
            await _userRequestRepository.SaveChangesAsync();
        }

        public async Task CloseRequestAsync(Guid id)
        {
            var userRequest = await _userRequestRepository.GetByIdAsync(id);
            if (userRequest is null)
                throw AppErrors.UserRequestNotFound;

            // "Kapalı" status'ünü bulalım
            var closedStatus = await _requestStatusRepository
                .GetAll(tracking: false)
                .FirstOrDefaultAsync(s => s.Name.ToLower().Contains("Tamamlandı") || s.Name.ToLower().Contains("closed"));

            if (closedStatus is not null)
            {
                userRequest.StatusId = closedStatus.Id;
            }

            userRequest.ClosedDate = DateTime.Now;
            userRequest.IsClosed = true;
            userRequest.UpdatedDate = DateTime.Now;

            _userRequestRepository.Update(userRequest);
            await _userRequestRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var userRequest = await _userRequestRepository.GetByIdAsync(id);
            if (userRequest is null)
                throw AppErrors.UserRequestNotFound;

            _userRequestRepository.Remove(userRequest);
            await _userRequestRepository.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════════════════
        // UserRequestMessage işlemleri
        // ══════════════════════════════════════════════════════════════════════

        public async Task<List<UserRequestMessageResponse>> GetMessagesByRequestIdAsync(Guid requestId)
        {
            var messages = await _userRequestMessageRepository
                .GetWhere(m => m.RequestId == requestId, tracking: false)
                .Include(m => m.SenderUser)
                    .ThenInclude(u => u.RoleUsers)
                        .ThenInclude(ru => ru.Role)
                .OrderBy(m => m.CreatedDate)
                .ToListAsync();

            return messages.Select(m => MapToMessageResponse(m)).ToList();
        }

        public async Task<UserRequestMessageResponse> AddMessageAsync(CreateUserRequestMessageRequest request)
        {
            var message = new UserRequestMessage
            {
                Id = Guid.NewGuid(),
                RequestId = request.RequestId,
                SenderUserId = request.SenderUserId,
                Message = request.Message,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _userRequestMessageRepository.AddAsync(message);
            await _userRequestMessageRepository.SaveChangesAsync();

            var isSenderAdmin = await _roleUserRepository
                .GetWhere(ru => ru.UserId == request.SenderUserId, tracking: false)
                .Include(ru => ru.Role)
                .AnyAsync(ru => ru.Role.RoleDescription.ToLower() == "admin");

            var userRequest = await _userRequestRepository.GetByIdAsync(request.RequestId);
            if (userRequest is not null)
            {
                if (isSenderAdmin)
                {
                    if (userRequest.AssignedUserId != request.SenderUserId)
                        userRequest.AssignedUserId = request.SenderUserId;

                    // Admin yanıtladı → Cevaplandı
                    userRequest.StatusId = Guid.Parse("8E0FDEEA-86D9-4987-8F03-DFDEF593BDE9");
                }
                else
                {
                    // Customer yanıtladı → Yanıt Bekliyor
                    userRequest.StatusId = Guid.Parse("DE7BFAD9-CF59-4CC8-8AC7-A9276E8BB8C0");
                }

                userRequest.UpdatedDate = DateTime.Now;
                _userRequestRepository.Update(userRequest);
                await _userRequestRepository.SaveChangesAsync();
            }

            var messageWithUser = await _userRequestMessageRepository
                .GetWhere(m => m.Id == message.Id, tracking: false)
                .Include(m => m.SenderUser)
                    .ThenInclude(u => u.RoleUsers)
                        .ThenInclude(ru => ru.Role)
                .FirstOrDefaultAsync();

            return MapToMessageResponse(messageWithUser!);
        }

        // ══════════════════════════════════════════════════════════════════════
        // Mail Helper
        // ══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Talep oluşturulduktan sonra talebi açan kullanıcıya bildirim maili gönderir.
        /// Mail gönderilemezse talep akışı engellenmez.
        /// </summary>
        private async Task SendRequestReceivedMailAsync(UserRequestResponse response)
        {
            try
            {
                var user = await _userRequestRepository
                    .GetWhere(r => r.Id == response.Id, tracking: false)
                    .Include(r => r.User)
                    .Select(r => r.User)
                    .FirstOrDefaultAsync();

                if (user is null || string.IsNullOrWhiteSpace(user.Email))
                    return;

                var allSettings = await _mailSettingService.GetAllAsync();
                var defaultSetting = allSettings.FirstOrDefault(ms => ms.IsFirst && !ms.IsBlocked);
                if (defaultSetting is null)
                    return;

                await _mailSettingService.SendRequestReceivedMailAsync(new SendRequestReceivedMailRequest(
                    MailSettingId: defaultSetting.Id,
                    To: user.Email,
                    UserName: $"{user.Name} {user.LastName}",
                    RequestNumber: response.RequestNo,
                    RequestCategory: response.CategoryName,
                    RequestPriority: response.PriorityName,
                    RequestDate: response.CreatedDate.ToString("dd.MM.yyyy HH:mm"),
                    DetailUrl: "#"));
            }
            catch
            {
                // Mail gönderimi başarısız olsa bile talep oluşturma engellenmez
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        // Mapping & Helper
        // ══════════════════════════════════════════════════════════════════════

        private async Task<string> GenerateRequestNoAsync()
        {
            var year = DateTime.Now.Year;
            var count = await _userRequestRepository
                .GetAll(tracking: false)
                .Where(r => r.CreatedDate.Year == year)
                .CountAsync();

            return $"REQ-{year}-{(count + 1):D5}";
        }

        private static UserRequestResponse MapToResponse(UserRequest r)
        {
            return new UserRequestResponse(
                r.Id,
                r.UserId,
                r.AssignedUserId,
                r.CategoryId,
                r.StatusId,
                r.PriorityId,
                r.RequestNo,
                r.Subject,
                r.Description,
                r.ClosedDate,
                r.IsClosed,
                r.IsBlocked,
                r.CreatedDate,
                r.UpdatedDate,
                r.Category?.Name ?? string.Empty,
                r.Status?.Name ?? string.Empty,
                r.Priority?.Name ?? string.Empty,
                r.User != null ? $"{r.User.Name} {r.User.LastName}" : string.Empty,
                r.AssignedUser != null ? $"{r.AssignedUser.Name} {r.AssignedUser.LastName}" : string.Empty);
        }

        private static UserRequestMessageResponse MapToMessageResponse(UserRequestMessage m)
        {
            var isAdmin = m.SenderUser?.RoleUsers?.Any(ru =>
                ru.Role != null && ru.Role.RoleDescription.Equals("Admin", StringComparison.OrdinalIgnoreCase)) ?? false;

            return new UserRequestMessageResponse(
                m.Id,
                m.RequestId,
                m.SenderUserId,
                m.Message,
                m.IsBlocked,
                m.CreatedDate,
                m.UpdatedDate,
                m.SenderUser != null ? $"{m.SenderUser.Name} {m.SenderUser.LastName}" : string.Empty,
                isAdmin ? "Admin" : "Customer");
        }
    }
}
