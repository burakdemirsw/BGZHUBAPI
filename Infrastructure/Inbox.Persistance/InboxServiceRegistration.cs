using System;
using Application.Services;
using Application.Services.BackgroundJobs;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.WhatsApp;
using Extension.Application.Services.MarketplaceQuestions;
using Inbox.Application.DTOs;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Persistance.Concretes.Repositories;
using Inbox.Persistance.Concretes.Services.Adapters;
using Inbox.Persistance.Concretes.Services.Complaints;
using Inbox.Persistance.Concretes.Services.Conversations;
using Inbox.Persistance.Concretes.Services.Projection;
using Inbox.Persistance.Concretes.Services.Reports;
using Inbox.Persistance.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Inbox.Persistance;

/// <summary>
/// Mesaj Merkezi'nin (bütün kanalların ortak gelen kutusu) DI kayıt merkezi; Program.cs ayrıca çağırır. Canlı bildirim
/// (IInboxNotifier) SignalR'a bağlı olduğu için Api katmanında kaydedilir.
/// </summary>
public static class InboxServiceRegistration
{
    public static void AddInboxServices(this IServiceCollection services, string connectionString, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Connection string cannot be null or empty.", nameof(connectionString));

        // Ana sistemle aynı veritabanı, ayrı bağlam.
        services.AddDbContextPool<InboxDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure(3)));
        services.AddScoped(typeof(IInboxRepository<>), typeof(InboxRepository<>));
        services.AddScoped<IInboxReferenceRepository, InboxReferenceRepository>();

        // Kanallar: her kaynak bir adaptör. Yeni kanal eklemek buraya bir satır eklemektir.
        services.AddScoped<IInboxChannelAdapter, MarketplaceQuestionInboxAdapter>();
        services.AddScoped<IInboxChannelAdapter, StorefrontChatInboxAdapter>();
        services.AddScoped<IInboxChannelAdapter, InstagramDirectInboxAdapter>();
        services.AddScoped<IInboxChannelAdapter, WhatsAppDirectInboxAdapter>();

        services.AddScoped<InboxAccessService>();
        services.AddScoped<IInboxService, InboxService>();
        services.AddScoped<IInboxBulkService, InboxBulkService>();

        // Sosyal Medya AI Asistanı'nın raporu: doğrudan mesajlar (Instagram, WhatsApp) Sohbetler'in tablolarından sayılır.
        services.AddScoped<IInboxDirectReportService, InboxDirectReportService>();

        // Müşteri şikâyetleri: panelden ve konuşmayı yürüten AI'dan (site asistanı) kaydedilir.
        services.AddScoped<IInboxComplaintService, InboxComplaintService>();
        services.AddScoped<IConversationComplaintRecorder, InboxComplaintRecorder>();

        // Durumu kendisi tutmayan kanalda (Instagram) "AI durduruldu" Sohbetler'in satırındadır; asistan buradan okur / yazar.
        services.AddScoped<IConversationAiPauseState, InboxAiPauseState>();

        // Aktarım: kaynaktaki değişiklik sıraya yazılır, arka planda işlenir; kaçanları ve geçmişi INBOX_SYNC işi aktarır.
        services.Configure<InboxSyncOptions>(configuration.GetSection(InboxSyncOptions.SectionName));
        services.AddScoped<InboxConversationWriter>();
        services.AddScoped<IInboxProjector, InboxProjector>();
        services.AddSingleton<IInboxProjectionQueue, InboxProjectionQueue>();
        services.AddSingleton<IMarketplaceQuestionChangeListener, MarketplaceQuestionInboxListener>();
        services.AddSingleton<IInstagramConversationChangeListener, InstagramInboxListener>();
        services.AddSingleton<IWhatsAppConversationChangeListener, WhatsAppInboxListener>();
        services.AddHostedService<InboxProjectionWorker>();
        services.AddScoped<IScheduledJob, InboxSyncJob>();
    }
}
