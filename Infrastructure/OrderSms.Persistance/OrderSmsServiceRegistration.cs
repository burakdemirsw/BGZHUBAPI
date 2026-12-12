using System;
using Application.Services.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Persistance.Concretes.Repositories;
using OrderSms.Persistance.Concretes.Services;
using OrderSms.Persistance.Concretes.Services.Dispatch;
using OrderSms.Persistance.Concretes.Services.Webhook;
using OrderSms.Persistance.Concretes.Sources;
using OrderSms.Persistance.Context;

namespace OrderSms.Persistance;

/// <summary>
/// E-Ticaret SMS uygulamasının DI kayıt merkezi. Ana sistemin ServiceRegistration'ına dokunulmaz; Program.cs bu metodu ayrıca
/// çağırır.
/// </summary>
public static class OrderSmsServiceRegistration
{
    public static void AddOrderSmsServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

        // Ana sistemle aynı veritabanı, ayrı bağlam (Storefront ile aynı yaklaşım).
        services.AddDbContextPool<OrderSmsDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure(3)));

        services.AddScoped(typeof(IOrderSmsRepository<>), typeof(OrderSmsRepository<>));
        services.AddScoped<IOrderSmsReferenceRepository, OrderSmsReferenceRepository>();

        services.Configure<OrderSmsDispatchOptions>(configuration.GetSection(OrderSmsDispatchOptions.SectionName));

        // E-ticaret sitesi katmanı: site başına bir kaynak; ayardaki eklentinin koduyla seçilir.
        services.AddScoped<IOrderSmsOrderSource, TicimaxOrderSmsSource>();

        services.AddScoped<IOrderSmsSettingService, OrderSmsSettingService>();
        services.AddScoped<IOrderSmsTemplateService, OrderSmsTemplateService>();
        services.AddScoped<IOrderSmsCargoMappingService, OrderSmsCargoMappingService>();
        services.AddScoped<IOrderSmsMessageService, OrderSmsMessageService>();
        services.AddScoped<IOrderSmsReportService, OrderSmsReportService>();

        // Şirket başına tur kendi kapsamında çalışır (OrderSmsDispatchService yeni scope açıp bunu çözer).
        services.AddScoped<OrderSmsJobSettings>();
        services.AddScoped<OrderSmsCompanyDispatcher>();
        services.AddScoped<IOrderSmsDispatchService, OrderSmsDispatchService>();

        // Ticimax bildirimi (webhook): istek kaydedip kuyruğa alır, tüketici SMS'i ayrı scope'ta gönderir.
        services.AddScoped<IOrderSmsWebhookService, OrderSmsWebhookService>();
        services.AddSingleton<OrderSmsWebhookQueue>();
        services.AddSingleton<IOrderSmsWebhookQueue>(provider => provider.GetRequiredService<OrderSmsWebhookQueue>());
        services.AddHostedService<OrderSmsWebhookWorker>();

        services.AddScoped<IScheduledJob, OrderSmsDispatchJob>();
    }
}
