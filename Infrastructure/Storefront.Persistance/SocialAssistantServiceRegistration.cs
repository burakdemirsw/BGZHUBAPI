using System;
using Application.Services.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.SocialAssistant;

namespace Storefront.Persistance;

/// <summary>
/// Sosyal Medya AI Asistanı'nın DI kayıtları. Asistan Storefront katmanındadır: ürün araçları, yönlendirmeler, mesai saatleri ve
/// şikâyet kaydı Web Sitesi AI Asistanı ile ortaktır. <see cref="StorefrontServiceRegistration.AddStorefrontServices"/> çağırır.
/// </summary>
internal static class SocialAssistantServiceRegistration
{
    public static void AddSocialAssistantServices(this IServiceCollection services)
    {
        // Kanallar: yeni kanal (WhatsApp) ISocialChannel uygulamasıyla eklenir; asistan ve ayarlar kanal koduna göre dallanmaz.
        services.AddScoped<ISocialChannel, InstagramSocialChannel>();
        services.AddScoped<ISocialChannel, WhatsAppSocialChannel>();

        services.AddScoped<SocialAssistantSettingService>();
        services.AddScoped<ISocialAssistantSettingService>(provider => provider.GetRequiredService<SocialAssistantSettingService>());
        services.AddScoped<ISocialAssistantChannelState>(provider => provider.GetRequiredService<SocialAssistantSettingService>());

        // Özellik grupları: asistan her cevapta hepsine sorar; kapalı özellik talimata ve araçlara girmez.
        services.AddScoped<ISocialAssistantTools, SocialAssistantCustomerTools>();
        services.AddScoped<ISocialAssistantTools, SocialAssistantSalesTools>();
        services.AddScoped<ISocialAssistantTools, SocialAssistantOrderTools>();
        services.AddScoped<ISocialAssistantTools, SocialAssistantAlertTools>();
        services.AddScoped<ISocialAssistantTools, SocialAssistantCouponTools>();
        services.AddScoped<ISocialAssistantTools, SocialAssistantTryOnTools>();
        services.AddScoped<SocialAssistantCheckoutTools>();
        services.AddScoped<ISocialAssistantTools>(provider => provider.GetRequiredService<SocialAssistantCheckoutTools>());

        // Sohbetten sipariş: sepet ve sipariş Web Sitesi AI Asistanı'nın kayıtlarıdır, konuşmanın kimliğiyle açılan oturuma bağlıdır;
        // havale takibinin mesajları konuşmaya kanaldan gider.
        services.AddScoped<SocialAssistantOrderSessions>();
        services.AddScoped<ISocialOrderMessenger, SocialAssistantOrderMessenger>();
        // Düğmeye basılarak ilerleyen sipariş: aynı araçlarla, AI'sız.
        services.AddScoped<SocialAssistantOrderButtons>();

        // Tahmini görsel: araç işi sıraya yazar, işçi görseli Web Sitesi AI Asistanı'yla ortak üreticiyle hazırlayıp yazışmaya gönderir.
        services.AddSingleton<SocialAssistantTryOnQueue>();
        services.AddScoped<SocialAssistantTryOnProcessor>();
        services.AddHostedService<SocialAssistantTryOnWorker>();

        services.AddScoped<SocialAssistantEngine>();
        services.AddScoped<SocialAssistantConversationProcessor>();
        services.AddScoped<ISocialAssistantReplyRunner, SocialAssistantReplyRunner>();
        services.AddScoped<IScheduledJob, SocialAssistantReplyJob>();
        services.AddSingleton<global::Application.Services.IPushNotificationTypeProvider, SocialAssistantPushNotificationTypeProvider>();

        // Müşterinin fotoğrafı / sesli mesajı kanalın adresinden indirilir; yalnız internetteki adreslere bağlanılır.
        services.AddScoped<SocialMediaDownloader>();
        services.AddHttpClient(SocialMediaDownloader.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.MaxResponseContentBufferSize = 15 * 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(StorefrontPublicHttpHandler.Create);
    }
}
