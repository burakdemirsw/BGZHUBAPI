using System;
using Application.Services;
using Application.Services.BackgroundJobs;
using CartReminder.Application.Repositories;
using CartReminder.Application.Services;
using CartReminder.Persistance.Concretes.Repositories;
using CartReminder.Persistance.Concretes.Services;
using CartReminder.Persistance.Concretes.Services.Common;
using CartReminder.Persistance.Concretes.Services.Dispatch;
using CartReminder.Persistance.Concretes.Sources;
using CartReminder.Persistance.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CartReminder.Persistance;

/// <summary>Sepet Hatırlatma uygulamasının DI kayıt merkezi; Program.cs ayrıca çağırır.</summary>
public static class CartReminderServiceRegistration
{
    public static void AddCartReminderServices(this IServiceCollection services, string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

        // Ana sistemle aynı veritabanı, ayrı bağlam (OrderSms ile aynı yaklaşım).
        services.AddDbContextPool<CartReminderDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure(3)));

        services.AddScoped(typeof(ICartReminderRepository<>), typeof(CartReminderRepository<>));
        services.AddScoped<ICartReminderReferenceRepository, CartReminderReferenceRepository>();

        // E-ticaret sitesi katmanı: site başına bir sipariş kaynağı ve bir çek sağlayıcısı. Yeni site buraya ikişer satırla eklenir.
        services.AddScoped<ICartReminderOrderSource, TicimaxCartReminderOrderSource>();
        services.AddScoped<ICartReminderVoucherProvider, TicimaxCartReminderVoucherProvider>();
        services.AddScoped<ICartReminderOrderSource, IkasCartReminderOrderSource>();
        services.AddScoped<ICartReminderVoucherProvider, IkasCartReminderVoucherProvider>();
        services.AddScoped<ICartReminderOrderSource, ShopifyCartReminderOrderSource>();
        services.AddScoped<ICartReminderVoucherProvider, ShopifyCartReminderVoucherProvider>();
        services.AddScoped<CartReminderSourceResolver>();

        services.AddScoped<ICartReminderSettingService, CartReminderSettingService>();
        services.AddScoped<ICartReminderVoucherService, CartReminderVoucherService>();
        services.AddScoped<ICartReminderStatusService, CartReminderStatusService>();
        services.AddScoped<ICartReminderMessageService, CartReminderMessageService>();

        // Şirket başına tur ve SMS başına gönderim kendi kapsamlarında çalışır.
        services.AddScoped<CartReminderScanner>();
        services.AddScoped<CartReminderSender>();
        services.AddScoped<CartReminderSendRunner>();
        services.AddScoped<CartReminderCompanyRunner>();
        services.AddScoped<ICartReminderDispatchService, CartReminderDispatchService>();
        services.AddScoped<IScheduledJob, CartReminderDispatchJob>();

        services.AddSingleton<IPushNotificationTypeProvider, CartReminderPushNotificationTypeProvider>();
        services.AddScoped<ICartReminderPushNotifier, CartReminderPushNotifier>();
    }
}
