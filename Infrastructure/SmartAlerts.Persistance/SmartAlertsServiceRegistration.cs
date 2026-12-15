using System;
using Application.Services;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Application.Services;
using SmartAlerts.Persistance.Concretes.Repositories;
using SmartAlerts.Persistance.Concretes.Services;
using SmartAlerts.Persistance.Concretes.Services.Check;
using SmartAlerts.Persistance.Concretes.Services.Common;
using SmartAlerts.Persistance.Concretes.Services.Reading;
using SmartAlerts.Persistance.Concretes.Services.Rules;
using SmartAlerts.Persistance.Context;

namespace SmartAlerts.Persistance;

/// <summary>
/// Akıllı Uyarılar uygulamasının DI kayıt merkezi. Kanal okuyucuları (IWmsOrderSourceAdapter, IStorefrontCatalogProvider)
/// WMS ve Storefront kayıtlarından gelir.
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

        services.Configure<SmartAlertCheckOptions>(configuration.GetSection(SmartAlertCheckOptions.SectionName));

        services.AddScoped<SmartAlertOrderReader>();
        services.AddScoped<SmartAlertProductReader>();
        services.AddScoped<SmartAlertRuleSettingsReader>();

        services.AddScoped<ISmartAlertSettingService, SmartAlertSettingService>();
        services.AddScoped<ISmartAlertRuleService, SmartAlertRuleService>();
        services.AddScoped<ISmartAlertProductService, SmartAlertProductService>();
        services.AddScoped<ISmartAlertService, SmartAlertService>();

        // Uyarı durumları: her biri bir sınıf; tanımları SmartAlertRuleCatalog'dadır.
        services.AddScoped<ISmartAlertRule, BestSellerOutRule>();
        services.AddScoped<ISmartAlertRule, BestSellerLowRule>();
        services.AddScoped<ISmartAlertRule, ShipDeadlineRule>();
        services.AddScoped<ISmartAlertRule, OrderFlowStoppedRule>();
        services.AddScoped<ISmartAlertRule, PriceDropRule>();
        services.AddScoped<ISmartAlertRule, ReturnRateRule>();
        services.AddScoped<ISmartAlertRule, BlacklistOrderRule>();

        // Şirket başına kontrol turu kendi kapsamında çalışır (SmartAlertCheckService yeni scope açıp bunu çözer).
        services.AddScoped<SmartAlertEvaluator>();
        services.AddScoped<SmartAlertCompanyChecker>();
        services.AddScoped<ISmartAlertCheckService, SmartAlertCheckService>();
        services.AddScoped<IScheduledJob, SmartAlertCheckJob>();
        services.AddSingleton<IPushNotificationTypeProvider, SmartAlertPushNotificationTypeProvider>();
    }
}
