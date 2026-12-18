using Application.Services.BackgroundJobs;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Instagram;
using Extension.Persistance.Concretes.Repositories;
using Extension.Persistance.Concretes.Services.Instagram;
using Microsoft.Extensions.DependencyInjection;

namespace Extension.Persistance;

/// <summary>
/// Instagram doğrudan mesajlarının (DM) DI kaydı. <c>AddExtensionServices</c>'ten sonra çağrılır (adlandırılmış HTTP istemcisi
/// ve eklenti repository'leri oradan gelir). Sohbetler'e aktarım Mesaj Merkezi'nin adaptöründedir (Inbox.Persistance).
/// </summary>
public static class InstagramServiceRegistration
{
    public static void AddInstagramServices(this IServiceCollection services)
    {
        services.AddOptions<InstagramOptions>().BindConfiguration(InstagramOptions.SectionName);
        services.AddOptions<InstagramPollOptions>().BindConfiguration(InstagramPollOptions.SectionName);
        services.AddScoped<IInstagramConversationRepository, InstagramConversationRepository>();
        services.AddScoped<IInstagramMessageRepository, InstagramMessageRepository>();
        services.AddScoped<IInstagramAppSettingRepository, InstagramAppSettingRepository>();
        services.AddScoped<InstagramGraphClient>();
        services.AddScoped<InstagramMediaStore>();
        services.AddScoped<InstagramConversationWriter>();
        services.AddScoped<IInstagramAccountService, InstagramAccountService>();
        services.AddScoped<IInstagramLoginService, InstagramLoginService>();
        services.AddScoped<IInstagramWebhookService, InstagramWebhookService>();
        services.AddScoped<IInstagramMessageService, InstagramMessageService>();
        services.AddScoped<IExtensionConnectionTester, InstagramConnectionTester>();

        // Meta uygulaması geliştirme modundayken webhook gelmez: mesajlar API'den okunur (Yönetim → Servisler'den kapatılır).
        services.AddScoped<IInstagramPollService, InstagramPollService>();
        services.AddScoped<IScheduledJob, InstagramMessagePollJob>();
    }
}
