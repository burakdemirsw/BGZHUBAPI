using System;
using System.Collections.Generic;
using Domain.Entities;

namespace Application.Services
{
    public interface IUserService
    {
        List<User> GetAll();
        User GetById(Guid id);
        User GetByEmail(string email);
        void Create(User user);
        void Update(User user);
        void Delete(Guid id);
    }
}
