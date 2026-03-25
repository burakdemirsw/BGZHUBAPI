using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.Common;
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

        public UserRequestService(
            IUserRequestRepository userRequestRepository,
            IUserRequestMessageRepository userRequestMessageRepository,
            IRequestStatusRepository requestStatusRepository)
        {
            _userRequestRepository = userRequestRepository;
            _userRequestMessageRepository = userRequestMessageRepository;
            _requestStatusRepository = requestStatusRepository;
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

            var userRequest = new UserRequest
            {
                Id = Guid.NewGuid(),
                UserId = request.UserId,
                AssignedUserId = null,
                CategoryId = request.CategoryId,
                StatusId = defaultStatus.Id,
                PriorityId = request.PriorityId,
                RequestNo = requestNo,
                Subject = request.Subject,
                Description = request.Description,
                ClosedDate = null,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _userRequestRepository.AddAsync(userRequest);
            await _userRequestRepository.SaveChangesAsync();

            return await GetByIdAsync(userRequest.Id);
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
                .FirstOrDefaultAsync(s => s.Name.ToLower().Contains("kapalı") || s.Name.ToLower().Contains("closed"));

            if (closedStatus is not null)
            {
                userRequest.StatusId = closedStatus.Id;
            }

            userRequest.ClosedDate = DateTime.Now;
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

            var messageWithUser = await _userRequestMessageRepository
                .GetWhere(m => m.Id == message.Id, tracking: false)
                .Include(m => m.SenderUser)
                .FirstOrDefaultAsync();

            return MapToMessageResponse(messageWithUser!);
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
            return new UserRequestMessageResponse(
                m.Id,
                m.RequestId,
                m.SenderUserId,
                m.Message,
                m.IsBlocked,
                m.CreatedDate,
                m.UpdatedDate,
                m.SenderUser != null ? $"{m.SenderUser.Name} {m.SenderUser.LastName}" : string.Empty);
        }
    }
}
