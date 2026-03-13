using Application.Repositories;
using Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Persistance.Concretes;
using Persistance.Context;

namespace Persistance
{
    public static class ServiceRegistration
    {
        public static void AddPersistanceServices(this IServiceCollection services)
        {
            services.AddScoped<AIMessageDbContext>();

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IUserService, UserService>();
        }
    }
}
