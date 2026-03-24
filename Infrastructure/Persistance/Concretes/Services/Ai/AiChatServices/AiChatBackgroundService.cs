using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Ai;
using Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Ai.AiChatServices;

/// <summary>
/// Channel'dan AI chat taleplerini okur, conversation bazlı debounce uygular.
/// Aynı conversation için ardışık mesajlar geldiğinde bekler, sessizlik süresince
/// yeni mesaj gelmezse tüm mesajları tek bir AI çağrısında işler.
/// </summary>
public sealed class AiChatBackgroundService : BackgroundService
{
    private readonly IAiChatQueueService _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AiChatBackgroundService> _logger;

    /// <summary>
    /// Son mesajdan sonra AI çağrısını tetiklemeden önce beklenen süre.
    /// Bu süre içinde yeni mesaj gelirse timer sıfırlanır.
    /// </summary>
    private static readonly TimeSpan DebounceDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Conversation bazlı debounce timer'ları.
    /// Key: ConversationId, Value: son kuyruğa giren job + CancellationTokenSource.
    /// </summary>
    private readonly ConcurrentDictionary<Guid, ConversationDebounceEntry> _pending = new();

    public AiChatBackgroundService(
        IAiChatQueueService queue,
        IServiceScopeFactory scopeFactory,
        ILogger<AiChatBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AiChatBackgroundService başlatıldı");

        await foreach (var job in _queue.DequeueAllAsync(stoppingToken))
        {
            ScheduleProcessing(job, stoppingToken);
        }

        _logger.LogInformation("AiChatBackgroundService durduruluyor");
    }

    /// <summary>
    /// Conversation için debounce timer'ını başlatır veya sıfırlar.
    /// Her yeni mesaj geldiğinde önceki bekleme iptal edilir ve yeni süre başlar.
    /// </summary>
    private void ScheduleProcessing(AiChatJob job, CancellationToken stoppingToken)
    {
        _pending.AddOrUpdate(
            job.ConversationId,
            // İlk mesaj: yeni entry oluştur ve timer başlat
            _ =>
            {
                var entry = new ConversationDebounceEntry(job);
                entry.ScheduleTimer(DebounceDelay, () => OnDebounceElapsed(job.ConversationId, stoppingToken));
                _logger.LogDebug("Debounce başlatıldı: ConversationId={ConversationId}", job.ConversationId);
                return entry;
            },
            // Sonraki mesajlar: timer'ı sıfırla, son job'u güncelle
            (_, existing) =>
            {
                existing.CancelTimer();
                existing.UpdateJob(job);
                existing.ScheduleTimer(DebounceDelay, () => OnDebounceElapsed(job.ConversationId, stoppingToken));
                _logger.LogDebug("Debounce sıfırlandı: ConversationId={ConversationId}", job.ConversationId);
                return existing;
            });
    }

    /// <summary>
    /// Debounce süresi dolduğunda çalışır. Conversation için AI işleme başlatır.
    /// </summary>
    private void OnDebounceElapsed(Guid conversationId, CancellationToken stoppingToken)
    {
        if (!_pending.TryRemove(conversationId, out var entry))
            return;

        entry.Dispose();

        // Fire-and-forget: BackgroundService bağlamında çalışır
        _ = ProcessConversationAsync(entry.LastJob, stoppingToken);
    }

    /// <summary>
    /// Scoped servisler oluşturur ve conversation'ın bekleyen mesajlarını tek seferde işler.
    /// Chat history zaten DB'den tüm mesajları çekeceği için ayrıca birleştirme gerekmez.
    /// </summary>
    private async Task ProcessConversationAsync(AiChatJob job, CancellationToken stoppingToken)
    {
        try
        {
            _logger.LogInformation(
                "AI işleme başlıyor (debounce sonrası): ConversationId={ConversationId}",
                job.ConversationId);

            await using var scope = _scopeFactory.CreateAsyncScope();
            var aiChatService = scope.ServiceProvider.GetRequiredService<IAiChatService>();
            var notificationService = scope.ServiceProvider.GetRequiredService<IChatNotificationService>();

            // Chat history DB'den çekilecek, tüm bekleyen mesajlar orada zaten var
            var request = new AiChatRequest(
                ConversationId: job.ConversationId,
                CompanyId: job.CompanyId,
                Message: string.Empty, // Mesaj zaten DB'de, chat history'den okunacak
                UserId: job.UserId,
                AssistantId: job.AssistantId);

            var response = await aiChatService.SendMessageAsync(request);

            if (response.Success && response.AssistantMessageId.HasValue)
            {
                await notificationService.NotifyNewMessageAsync(
                    job.ConversationId,
                    new ChatMessageNotification(
                        response.AssistantMessageId.Value,
                        job.ConversationId,
                        response.Response,
                        null,
                        "assistant",
                        false,
                        DateTime.UtcNow));

                _logger.LogInformation(
                    "AI yanıtı gönderildi: ConversationId={ConversationId}, Tokens={Tokens}",
                    job.ConversationId, response.TotalTokens);
            }
            else if (!response.Success)
            {
                _logger.LogWarning(
                    "AI işleme başarısız: ConversationId={ConversationId}, Error={Error}",
                    job.ConversationId, response.Error);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex,
                "AI işleme hatası: ConversationId={ConversationId}",
                job.ConversationId);
        }
    }

    public override void Dispose()
    {
        foreach (var entry in _pending.Values)
        {
            entry.Dispose();
        }

        _pending.Clear();
        base.Dispose();
    }

    /// <summary>
    /// Conversation bazlı debounce durumunu tutar.
    /// Timer ve son job bilgisini yönetir.
    /// </summary>
    private sealed class ConversationDebounceEntry : IDisposable
    {
        private CancellationTokenSource? _cts;
        public AiChatJob LastJob { get; private set; }

        public ConversationDebounceEntry(AiChatJob job)
        {
            LastJob = job;
        }

        public void UpdateJob(AiChatJob job) => LastJob = job;

        public void ScheduleTimer(TimeSpan delay, Action onElapsed)
        {
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delay, token);
                    if (!token.IsCancellationRequested)
                    {
                        onElapsed();
                    }
                }
                catch (OperationCanceledException)
                {
                    // Timer iptal edildi (yeni mesaj geldi), beklenen durum
                }
            }, CancellationToken.None);
        }

        public void CancelTimer()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        public void Dispose()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }
    }
}
