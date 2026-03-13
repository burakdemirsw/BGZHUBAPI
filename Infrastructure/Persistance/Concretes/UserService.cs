using System;
using System.Collections.Generic;
using System.Linq;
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

        public List<User> GetAll()
        {
            return _userRepository.GetAll(tracking: false).ToList();
        }

        public User GetById(Guid id)
        {
            return _userRepository.GetById(id);
        }

        public User GetByEmail(string email)
        {
            return _userRepository.GetSingle(u => u.Email == email, tracking: false);
        }

        public void Create(User user)
        {
            user.Id = Guid.NewGuid();
            user.CreatedDate = DateTime.UtcNow;
            user.UpdatedDate = DateTime.UtcNow;

            _userRepository.Add(user);
            _userRepository.SaveChanges();
        }

        public void Update(User user)
        {
            user.UpdatedDate = DateTime.UtcNow;

            _userRepository.Update(user);
            _userRepository.SaveChanges();
        }

        public void Delete(Guid id)
        {
            var user = _userRepository.GetById(id);
            if (user == null)
                throw new InvalidOperationException("User not found.");

            _userRepository.Remove(user);
            _userRepository.SaveChanges();
        }
    }
}
