using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Common;
using Storefront.Persistance.Concretes.Services.TryOn;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Sıradaki tahmini görsel. Widget asistanın bellekte kurduğu mağaza bilgisidir (ürün okunur). PhotoJpeg: müşterinin fotoğrafı; yalnız
/// bellekte durur, veritabanına ve dosya deposuna yazılmaz. IsSalesTrackingEnabled: görselin altındaki ürün bağlantısına takip kodu.
/// </summary>
internal sealed record SocialAssistantTryOnJob(
    Guid ImageId,
    string ChannelCode,
    Guid ConversationId,
    StorefrontWidget Widget,
    string ProductId,
    StorefrontTryOnInput Input,
    byte[]? PhotoJpeg,
    bool IsSalesTrackingEnabled);

/// <summary>
/// Sosyal medya tahmini görsel işlerinin sırası (bellekte). Sıra kalıcı değildir: API kapanırsa yarıdaki iş kaybolur, kaydı süresi
/// dolunca günlük sınıra sayılmaz.
/// </summary>
internal sealed class SocialAssistantTryOnQueue
{
    /// <summary>Sıra bu kadar dolduysa sağlayıcı cevap vermiyordur; yeni iş alınmaz.</summary>
    private const int Capacity = 50;

    private readonly Channel<SocialAssistantTryOnJob> _channel = Channel.CreateBounded<SocialAssistantTryOnJob>(Capacity);

    public bool TryEnqueue(SocialAssistantTryOnJob job) => _channel.Writer.TryWrite(job);

    public IAsyncEnumerable<SocialAssistantTryOnJob> ReadAllAsync(CancellationToken cancellationToken)
        => _channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>
/// Sıradaki görselleri hazırlar (kuyruk tüketicisi; dbo.BackgroundJobs'ta zamanlanmış iş değildir). Her iş kendi kapsamında çalışır,
/// birinin hatası diğerlerini durdurmaz.
/// </summary>
internal sealed class SocialAssistantTryOnWorker(
    IServiceScopeFactory scopeFactory,
    SocialAssistantTryOnQueue queue,
    ILogger<SocialAssistantTryOnWorker> logger) : BackgroundService
{
    private const int MaxParallelJobs = 2;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelJobs, CancellationToken = stoppingToken };
            await Parallel.ForEachAsync(queue.ReadAllAsync(stoppingToken), options, ProcessAsync);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor
        }
    }

    private async ValueTask ProcessAsync(SocialAssistantTryOnJob job, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SocialAssistantTryOnProcessor>().ProcessAsync(job, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sosyal medya tahmini görseli hazırlanamadı: ImageId={ImageId}, Conversation={ConversationId}", job.ImageId, job.ConversationId);
        }
    }
}

/// <summary>
/// Tek görselin hazırlanması ve gönderilmesi: görsel üretilir, kayıt tamamlanır, yazışmaya önce kısa yazı, sonra görsel ve ürünün kartı
/// gider. Oluşturulamazsa müşteriye nedeni yazılır. Cevap penceresi kapandıysa gönderilmez (yalnız loglanır).
/// </summary>
internal sealed class SocialAssistantTryOnProcessor(
    StorefrontTryOnGenerator generator,
    IStorefrontProductService productService,
    IStorefrontRepository<StorefrontTryOnImage> imageRepository,
    IEnumerable<ISocialChannel> channels,
    ILogger<SocialAssistantTryOnProcessor> logger)
{
    /// <summary>Sonuç, asistanın "hazırlanıyor" cevabından önce gitmesin (hızlı biten hata).</summary>
    private static readonly TimeSpan MinResultDelay = TimeSpan.FromSeconds(10);

    private const string ReadyText = "Tahmini görseliniz hazır. Görsel yapay zekâyla oluşturuldu; ürünün üzerinizdeki gerçek duruşu farklı olabilir.";
    private const string FailedText = "Görseli şu anda oluşturamadım. Biraz sonra yeniden deneyebilirsiniz.";

    public async Task ProcessAsync(SocialAssistantTryOnJob job, CancellationToken cancellationToken)
    {
        var record = await imageRepository.GetWhere(i => i.Id == job.ImageId).FirstOrDefaultAsync(cancellationToken);
        if (record is not { StatusCode: StorefrontCodes.TryOnStatuses.Pending })
            return;

        var (product, url) = await GenerateAsync(job, cancellationToken);
        var wait = record.CreatedDate + MinResultDelay - DateTime.UtcNow;
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, cancellationToken);

        var now = DateTime.UtcNow;
        record.StatusCode = url is null ? StorefrontCodes.TryOnStatuses.Failed : StorefrontCodes.TryOnStatuses.Ready;
        record.ImageUrl = url;
        record.CompletedDate = now;
        record.UpdatedDate = now;
        await imageRepository.SaveChangesAsync();

        if (channels.FirstOrDefault(c => c.ChannelCode == job.ChannelCode) is not { } channel)
            return;

        try
        {
            if (url is null || product is null)
            {
                await channel.SendTextAsync(job.ConversationId, FailedText, cancellationToken);
                return;
            }

            await channel.SendTextAsync(job.ConversationId, ReadyText, cancellationToken);
            await channel.SendImageAsync(job.ConversationId, url, $"Tahmini görsel: {product.Name}", cancellationToken);
            if (StorefrontProductCards.Create(product, job.Widget.AllowedDomains) is { } card)
                await channel.SendProductsAsync(job.ConversationId, [SocialAssistantCards.From(card, job.IsSalesTrackingEnabled, job.ChannelCode)], cancellationToken);
        }
        catch (AppException ex)
        {
            logger.LogWarning(ex, "Sosyal medya tahmini görseli gönderilemedi. Conversation={ConversationId}", job.ConversationId);
        }
    }

    /// <summary>Görseli üretip saklar; ürün okunamaz, müşterinin fotoğrafı okunamaz ya da üretilemezse adres null.</summary>
    private async Task<(StorefrontCatalogProductModel? Product, string? Url)> GenerateAsync(SocialAssistantTryOnJob job, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(StorefrontTryOnRules.JobTimeout);
        StorefrontCatalogProductModel? product = null;
        try
        {
            product = await productService.GetProductAsync(job.Widget, job.ProductId, timeout.Token);
            if (product is not { IsActive: true })
                return (product, null);

            StorefrontTryOnPhoto? photo = null;
            if (job.PhotoJpeg is { } jpeg && (photo = generator.ReadPhoto(jpeg)) is null)
            {
                logger.LogWarning("Sosyal medya tahmini görseli için müşterinin fotoğrafı okunamadı. Conversation={ConversationId}", job.ConversationId);
                return (product, null);
            }

            var url = await generator.GenerateAsync(job.Widget, product, job.Input, photo,
                new AiRequestLogContext(job.Widget.CompanyId, Source: AiRequestSources.SocialAssistantTryOn, SourceRecordId: job.ConversationId),
                job.ConversationId, timeout.Token);
            return (product, url);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Sosyal medya tahmini görseli süresinde hazırlanamadı. Conversation={ConversationId}", job.ConversationId);
            return (product, null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sosyal medya tahmini görseli hazırlanamadı. Conversation={ConversationId}", job.ConversationId);
            return (product, null);
        }
    }
}
