using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Application.Services.BackgroundJobs;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Persistance.Concretes.Repositories;
using Storefront.Persistance.Concretes.Services;
using Storefront.Persistance.Concretes.Services.Catalog;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Checkout;
using Storefront.Persistance.Concretes.Services.Conversation;
using Storefront.Persistance.Concretes.Services.Order;
using Storefront.Persistance.Context;

namespace Storefront.Persistance;

/// <summary>
/// Site chatbotu (Storefront) uygulamasının DI kayıt merkezi. Ana sistemin ServiceRegistration'ına dokunulmaz;
/// Program.cs bu metodu ayrıca çağırır.
/// </summary>
public static class StorefrontServiceRegistration
{
    public static void AddStorefrontServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

        // Ana sistemle aynı veritabanı, ayrı bağlam (WmsDbContext ile aynı yaklaşım).
        services.AddDbContextPool<StorefrontDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure(3)));

        services.AddScoped(typeof(IStorefrontRepository<>), typeof(StorefrontRepository<>));
        services.AddScoped<IStorefrontReferenceRepository, StorefrontReferenceRepository>();

        // Panelin kendi adresleri (Cors:AllowedOrigins) önizleme için her widget'ta izinlidir.
        var panelOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.Configure<StorefrontChatOptions>(configuration.GetSection(StorefrontChatOptions.SectionName));
        services.PostConfigure<StorefrontChatOptions>(o => o.PanelOrigins = panelOrigins);

        services.AddScoped<IStorefrontCatalogRepository, StorefrontCatalogRepository>();
        services.Configure<StorefrontCatalogSyncOptions>(configuration.GetSection(StorefrontCatalogSyncOptions.SectionName));

        services.AddScoped<IStorefrontWidgetService, StorefrontWidgetService>();
        services.AddScoped<IStorefrontPaymentSettingsService, StorefrontPaymentSettingsService>();
        services.AddScoped<IStorefrontChatService, StorefrontChatService>();
        // Panel: sohbetleri listeleme / cevaplama. Canlı bildirim (IStorefrontChatNotifier) SignalR'a bağlı olduğu için
        // Api katmanında (Program.cs) kaydedilir.
        services.AddScoped<IStorefrontConversationService, StorefrontConversationService>();

        // Ürün okuma: platform başına bir uyarlayıcı; eklentinin koduyla seçilir.
        services.AddScoped<IStorefrontCatalogProvider, TicimaxStorefrontCatalogProvider>();
        services.AddScoped<IStorefrontCatalogService, StorefrontCatalogService>();
        services.AddScoped<IStorefrontProductService, StorefrontProductService>();
        services.AddScoped<IStorefrontCartService, StorefrontCartService>();
        services.AddScoped<IStorefrontAssistantService, StorefrontAssistantService>();

        // Sipariş tamamlama: platform başına bir sipariş uyarlayıcısı (üye, adres, sipariş yazar).
        services.AddScoped<IStorefrontOrderGateway, TicimaxStorefrontOrderGateway>();
        services.AddScoped<StorefrontOrderGatewayResolver>();
        services.AddScoped<IStorefrontCustomerService, StorefrontCustomerService>();
        services.AddScoped<IStorefrontPhoneVerificationService, StorefrontPhoneVerificationService>();
        services.AddScoped<IStorefrontPaymentMethodService, StorefrontPaymentMethodService>();
        services.AddScoped<IStorefrontOrderPlacementService, StorefrontOrderPlacementService>();
        services.AddScoped<IStorefrontCheckoutService, StorefrontCheckoutService>();

        services.AddScoped<IScheduledJob, StorefrontCatalogSyncJob>();
    }
}
