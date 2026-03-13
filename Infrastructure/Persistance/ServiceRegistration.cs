using System;
using Application.Repositories;
using Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Concretes;
using Persistance.Context;

namespace Persistance
{
    public static class ServiceRegistration
    {
        public static void AddPersistanceServices(this IServiceCollection services, string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

            services.AddScoped<AIMessageDbContext>(sp => new AIMessageDbContext(connectionString));

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<ILogService, LogService>();
        }
    }
}
