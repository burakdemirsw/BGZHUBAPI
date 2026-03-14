using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.User;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;

        public UserService(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        public async Task<(List<UserResponse> Items, int TotalCount)> GetAllAsync(int page, int pageSize)
        {
            var query = _userRepository.GetAll(tracking: false);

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
                LastLoginDate = DateTime.UtcNow,
                RefreshToken = string.Empty,
                RefreshTokenEndDate = DateTime.UtcNow,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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
            user.Email = request.Email;
            user.Gender = request.Gender;
            user.IsBlocked = request.IsBlocked;
            user.UpdatedDate = DateTime.UtcNow;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user is null)
                throw AppErrors.UserNotFound;

            _userRepository.Remove(user);
            await _userRepository.SaveChangesAsync();
        }

        private static UserResponse MapToResponse(User u)
        {
            return new UserResponse(
                u.Id, u.Name, u.LastName, u.Email, u.Gender,
                u.LastLoginDate, u.IsBlocked, u.CreatedDate, u.UpdatedDate);
        }
    }
}
