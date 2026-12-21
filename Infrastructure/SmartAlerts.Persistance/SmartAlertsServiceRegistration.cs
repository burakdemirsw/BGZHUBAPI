using System;
using Application.Services;
using Extension.Application.Services.Webhook;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Persistance.Concretes.Repositories;
using SmartAlerts.Persistance.Concretes.Services;
using SmartAlerts.Persistance.Concretes.Services.Evaluation;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Webhook;
using SmartAlerts.Persistance.Context;

namespace SmartAlerts.Persistance;

/// <summary>
/// Akıllı Uyarılar uygulamasının DI kayıt merkezi. Uyarılar yalnız sitenin bildirimiyle (webhook) çalışır; zamanlanmış iş
/// yoktur. Kanal okuyucuları (IWmsOrderSourceAdapter, IStorefrontCatalogProvider, IStorefrontProductLookupProvider) WMS ve
/// Storefront kayıtlarından gelir.
/// </summary>
public static class SmartAlertsServiceRegistration
{
    public static void AddSmartAlertsServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

        // Ana sistemle aynı veritabanı, ayrı bağlam (OrderSms ile aynı yaklaşım).
        services.AddDbContextPool<SmartAlertsDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure(3)));

        services.AddScoped(typeof(ISmartAlertRepository<>), typeof(SmartAlertRepository<>));
        services.AddScoped<ISmartAlertReferenceRepository, SmartAlertReferenceRepository>();
        services.AddScoped<ISmartAlertOrderRepository, SmartAlertOrderRepository>();
        services.AddScoped<ISmartAlertProductRepository, SmartAlertProductRepository>();

        services.AddScoped<SmartAlertProductReader>();
        services.AddScoped<SmartAlertAutomationReader>();
        services.AddScoped<SmartAlertEvaluator>();
        services.AddScoped<SmartAlertExpiry>();

        services.AddScoped<ISmartAlertSettingService, SmartAlertSettingService>();
        services.AddScoped<ISmartAlertAutomationService, SmartAlertAutomationService>();
        services.AddScoped<ISmartAlertProductService, SmartAlertProductService>();
        services.AddScoped<ISmartAlertProductGroupService, SmartAlertProductGroupService>();
        services.AddScoped<ISmartAlertService, SmartAlertService>();
        services.AddScoped<ICompanyReportSource, SmartAlertCompanyReportSource>();

        // Sitelerin sipariş ve ürün bildirimleri eklenti katmanından (api/integrations/{ticimax|ikas|shopify}/webhook/{order|product|stock}/…)
        // buraya gelir; istek kuyruğa alınır, tüketici siteden okuyup otomasyonları kendi scope'unda çalıştırır. ikas'ın ve Shopify'ın
        // adresleri site seçilince siteye API'den kaydedilir (SmartAlertSettingService → IExtensionWebhookService.SubscribeAsync).
        services.AddScoped<IExtensionWebhookHandler, TicimaxSmartAlertWebhookHandler>();
        services.AddScoped<IExtensionWebhookHandler, IkasSmartAlertWebhookHandler>();
        services.AddScoped<IExtensionWebhookHandler, ShopifySmartAlertWebhookHandler>();
        services.AddScoped<SmartAlertWebhookProcessor>();
        services.AddSingleton<SmartAlertWebhookQueue>();
        services.AddHostedService<SmartAlertWebhookWorker>();

        // Telefon bildirimi tipleri: olay başına bir tip, API açılırken yazılır.
        services.AddSingleton<IPushNotificationTypeProvider, SmartAlertPushNotificationTypeProvider>();
    }
}
