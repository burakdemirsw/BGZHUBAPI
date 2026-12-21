using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.WhatsApp;
using Extension.Persistance.Concretes.Repositories;
using Extension.Persistance.Concretes.Services.WhatsApp;
using Microsoft.Extensions.DependencyInjection;

namespace Extension.Persistance;

/// <summary>
/// WhatsApp Business mesajlarının DI kaydı. <c>AddInstagramServices</c>'ten sonra çağrılır: Meta uygulaması ortaktır, bildirimin
/// doğrulaması Instagram'ın bildirim servisindedir ve ayarlar (Graph sürümü, medya sınırı) appsettings → Instagram'dan okunur.
/// Sohbetler'e aktarım Mesaj Merkezi'nin adaptöründedir (Inbox.Persistance).
/// </summary>
public static class WhatsAppServiceRegistration
{
    public static void AddWhatsAppServices(this IServiceCollection services)
    {
        services.AddScoped<IWhatsAppConversationRepository, WhatsAppConversationRepository>();
        services.AddScoped<IWhatsAppMessageRepository, WhatsAppMessageRepository>();
        services.AddScoped<WhatsAppGraphClient>();
        services.AddScoped<WhatsAppMediaStore>();
        services.AddScoped<WhatsAppConversationWriter>();
        services.AddScoped<IWhatsAppAccountService, WhatsAppAccountService>();
        services.AddScoped<IWhatsAppWebhookService, WhatsAppWebhookService>();
        services.AddScoped<IWhatsAppMessageService, WhatsAppMessageService>();
        services.AddScoped<IExtensionConnectionTester, WhatsAppConnectionTester>();
    }
}
