using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wms.Application.DTOs.OrderImport;
using Wms.Application.Repositories;
using Wms.Application.Services;
using Wms.Persistance.Concretes.Repositories;
using Wms.Persistance.Concretes.Services;
using Wms.Persistance.Concretes.Services.OrderImport;
using Wms.Persistance.Concretes.Services.Queries;
using Wms.Persistance.Concretes.Services.OrderImport.Adapters;
using Wms.Persistance.Context;

namespace Wms.Persistance
{
    /// <summary>
    /// WMS katmanının DI kayıt merkezi. Ana sistemin ServiceRegistration'ına dokunulmaz;
    /// Program.cs bu metodu ayrıca çağırır.
    /// </summary>
    public static partial class WmsServiceRegistration
    {
        public static void AddWmsServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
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

            // Kayıt sahibi çözümü (audit kolonları zorunlu): tüm WMS servisleri bunu kullanır.
            services.AddScoped<IWmsSystemUserProvider, WmsSystemUserProvider>();

            // 1-{tür}-{sıra} biçimindeki kodların (müşteri, sipariş, depo) ortak sıra üreteci.
            services.AddScoped<IWmsCodeSequenceService, WmsCodeSequenceService>();

            // El yazımı (iş mantığı eklenmiş) servisler.
            services.AddScoped<IWmsOfficeRepository, WmsOfficeRepository>();
            services.AddScoped<IWmsWarehouseRepository, WmsWarehouseRepository>();
            services.AddScoped<IWmsWarehouseService, WmsWarehouseService>();

            // Tüm modüllerin ortak işlem günlüğü (sipariş aktarımı, fatura, stok, iade).
            services.AddScoped<IWmsOperationLogRepository, WmsOperationLogRepository>();
            services.AddScoped<IWmsOperationLogService, WmsOperationLogService>();

            // WMS ayarları: kategori → tanım → şirket değeri.
            services.AddScoped<IWmsSettingService, WmsSettingService>();

            // Sipariş / müşteri / ürün ekranlarının liste + detay okuma servisleri (salt okunur, WmsDbContext).
            services.AddScoped<IWmsOrderQueryService, WmsOrderQueryService>();
            services.AddScoped<IWmsCustomerQueryService, WmsCustomerQueryService>();
            services.AddScoped<IWmsItemQueryService, WmsItemQueryService>();

            // Sipariş aktarımı: pazaryeri/website → WMS. Adaptörler yalnızca Extension.Application sözleşmelerini kullanır.
            services.Configure<WmsOrderSyncOptions>(configuration.GetSection(WmsOrderSyncOptions.SectionName));
            services.AddScoped<IWmsOrderImportSettingRepository, WmsOrderImportSettingRepository>();
            services.AddScoped<IWmsOrderImportSettingService, WmsOrderImportSettingService>();
            services.AddScoped<IWmsOrderSourceAdapter, TrendyolOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, HepsiburadaOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, IkasOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, ShopifyOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, BoynerOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, BeymenOrderSourceAdapter>();
            services.AddScoped<IWmsOrderSourceAdapter, TicimaxOrderSourceAdapter>();
            services.AddScoped<IWmsOrderImportService, WmsOrderImportService>();
            services.AddScoped<IWmsOrderSyncService, WmsOrderSyncService>();
            services.AddHostedService<WmsOrderSyncBackgroundService>();
        }
    }
}
