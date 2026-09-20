using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Repositories;
using Wms.Persistance.Concretes.Services;
using Wms.Persistance.Context;

namespace Wms.Persistance
{
    /// <summary>
    /// WMS katmanının DI kayıt merkezi. Ana sistemin ServiceRegistration'ına dokunulmaz;
    /// Program.cs bu metodu ayrıca çağırır.
    /// </summary>
    public static partial class WmsServiceRegistration
    {
        public static void AddWmsServices(this IServiceCollection services, string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

            // Ana sistemle aynı veritabanı, ayrı bağlam. Pool ana bağlamla paylaşılmaz;
            // yük testinde Max Pool Size iki bağlamın toplamına göre ayarlanmalıdır.
            services.AddDbContextPool<WmsDbContext>(options =>
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.CommandTimeout(300);
                    sqlOptions.EnableRetryOnFailure(3);
                }));

            // Tablo başına üretilmiş repository + service çiftleri.
            AddWmsGeneratedServices(services);

            // El yazımı (iş mantığı eklenmiş) servisler.
            services.AddScoped<IWmsOfficeRepository, WmsOfficeRepository>();
            services.AddScoped<IWmsWarehouseRepository, WmsWarehouseRepository>();
            services.AddScoped<IWmsWarehouseService, WmsWarehouseService>();
        }
    }
}
