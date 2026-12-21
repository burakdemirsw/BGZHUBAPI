using System;
using Extension.Application.Services.Cargo;
using Extension.Application.Services.Webhook;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Persistance.Concretes.Repositories;
using OrderSms.Persistance.Concretes.Services;
using OrderSms.Persistance.Concretes.Services.Common;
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
        services.AddScoped<IOrderSmsOrderSource, IkasOrderSmsSource>();
        services.AddScoped<IOrderSmsOrderSource, ShopifyOrderSmsSource>();

        services.AddScoped<IOrderSmsSettingService, OrderSmsSettingService>();
        services.AddScoped<IOrderSmsTemplateService, OrderSmsTemplateService>();
        services.AddScoped<IOrderSmsCargoMappingService, OrderSmsCargoMappingService>();
        // Kargo Eşleme site düzeyindedir; sohbetteki kargo hareketleri (Extension → IOrderCargoTrackingService) da bunu okur.
        services.AddScoped<ISiteCargoMappingReader, OrderSmsSiteCargoMappingReader>();
        services.AddScoped<OrderSmsKnownChannelReader>();
        services.AddScoped<IOrderSmsChannelService, OrderSmsChannelService>();
        services.AddScoped<IOrderSmsMessageService, OrderSmsMessageService>();
        services.AddScoped<IOrderSmsWebhookEventService, OrderSmsWebhookEventService>();
        services.AddScoped<IOrderSmsReportService, OrderSmsReportService>();
        services.AddScoped<global::Application.Services.ICompanyReportSource, OrderSmsCompanyReportSource>();

        // Şirket başına takip turu kendi kapsamında çalışır (OrderSmsDispatchService yeni scope açıp bunu çözer).
        services.AddScoped<OrderSmsCompanyDispatcher>();
        services.AddScoped<IOrderSmsDispatchService, OrderSmsDispatchService>();

        // Telefon bildirimleri: tipler API açılırken yazılır; takip turu ve elle tarama site / SMS sorunlarını bildirir.
        services.AddSingleton<global::Application.Services.IPushNotificationTypeProvider, OrderSmsPushNotificationTypeProvider>();
        services.AddScoped<IOrderSmsPushNotifier, OrderSmsPushNotifier>();

        // SMS sitenin bildirimiyle (webhook) gider; zamanlanmış iş yoktur. İstek bildirimi kaydedip kuyruğa alır,
        // tüketici SMS'i ayrı scope'ta gönderir ve takip turunu (yeniden denemeler) çalıştırır.
        services.AddScoped<IOrderSmsWebhookService, OrderSmsWebhookService>();
        // Ticimax sipariş bildirimi eklenti katmanından (api/integrations/ticimax/webhook/order/…) buraya gelir.
        services.AddScoped<IExtensionWebhookHandler, TicimaxOrderSmsWebhookHandler>();
        // ikas'ınki …/ikas/webhook/order/… ve …/order-created/…'a gelir; adresler site seçilince ikas'a kaydedilir.
        services.AddScoped<IExtensionWebhookHandler, IkasOrderSmsWebhookHandler>();
        // Shopify'ınki …/shopify/webhook/order/… ve …/order-created/…'a gelir; adresler site seçilince Shopify'a kaydedilir.
        services.AddScoped<IExtensionWebhookHandler, ShopifyOrderSmsWebhookHandler>();
        services.AddSingleton<OrderSmsWebhookQueue>();
        services.AddSingleton<IOrderSmsWebhookQueue>(provider => provider.GetRequiredService<OrderSmsWebhookQueue>());
        services.AddHostedService<OrderSmsWebhookWorker>();
    }
}
