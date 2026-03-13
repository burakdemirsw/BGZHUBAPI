using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;

namespace Persistance.Concretes
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;

        public UserService(IUserRepository userRepository)
        {
            _userRepository = userRepository;
        }

        public async Task<List<User>> GetAllAsync()
        {
            return await _userRepository.GetAll(tracking: false).ToListAsync();
        }

        public async Task<User> GetByIdAsync(Guid id)
        {
            return await _userRepository.GetByIdAsync(id);
        }

        public async Task<User> GetByEmailAsync(string email)
        {
            return await _userRepository.GetSingleAsync(u => u.Email == email, tracking: false);
        }

        public async Task CreateAsync(User user)
        {
            user.Id = Guid.NewGuid();
            user.CreatedDate = DateTime.UtcNow;
            user.UpdatedDate = DateTime.UtcNow;

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task UpdateAsync(User user)
        {
            user.UpdatedDate = DateTime.UtcNow;

            _userRepository.Update(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user == null)
                throw new InvalidOperationException("User not found.");

            _userRepository.Remove(user);
            await _userRepository.SaveChangesAsync();
        }
    }
}
