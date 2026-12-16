using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Application.DTOs.Common;
using Ai.Application.Services;
using Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services.AiChatServices;
/// <summary>
/// Kuyruktan AI chat taleplerini okur, conversation bazlı debounce uygular ve işler.
/// Aynı conversation için ardışık mesajlar geldiğinde bekler; sessizlik süresince yeni mesaj
/// gelmezse yanıtlanmamış tüm mesajları tek AI çağrısında işler.
/// Gerçek eşzamanlılık IAiChatConcurrencyLimiter tarafından sınırlandığından bekleyen görev sayısı
/// sınırsız olsa da aynı anda çalışan LLM/DB işi sabittir.
/// </summary>
public sealed class AiChatBackgroundService : BackgroundService
{
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(25);

    private readonly IAiChatQueueService _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AiChatBackgroundService> _logger;
    private readonly TimeSpan _debounceDelay;
    private readonly ConcurrentDictionary<Guid, ConversationDebounceEntry> _pending = new();
    private int _inFlightCount;

    public AiChatBackgroundService(
        IAiChatQueueService queue,
        IServiceScopeFactory scopeFactory,
        IOptions<AiChatProcessingOptions> options,
        ILogger<AiChatBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _debounceDelay = TimeSpan.FromSeconds(Math.Max(0, options.Value.DebounceSeconds));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AiChatBackgroundService başlatıldı. Debounce={DebounceSeconds}s", _debounceDelay.TotalSeconds);

        try
        {
            await foreach (var job in _queue.DequeueAllAsync(stoppingToken))
                Schedule(job, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal kapanış.
        }

        _logger.LogInformation("AiChatBackgroundService durduruluyor. InFlight={InFlight}", _inFlightCount);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        // Devam eden turların yanıtını kaybetmemek için kısa süre beklenir.
        var deadline = DateTime.UtcNow + DrainTimeout;
        while (Volatile.Read(ref _inFlightCount) > 0 && DateTime.UtcNow < deadline)
            await Task.Delay(200, CancellationToken.None);
    }

    /// <summary>
    /// Conversation için debounce zamanlayıcısını başlatır veya sıfırlar.
    /// Entry tam o anda tamamlanıyorsa yeni entry oluşturulur; hiçbir job kaybolmaz.
    /// </summary>
    private void Schedule(AiChatJob job, CancellationToken stoppingToken)
    {
        while (true)
        {
            var entry = _pending.GetOrAdd(job.ConversationId, _ => new ConversationDebounceEntry());
            if (entry.TryTouch(job, _debounceDelay, () => OnDebounceElapsed(job.ConversationId, stoppingToken)))
                return;
        }
    }

    private void OnDebounceElapsed(Guid conversationId, CancellationToken stoppingToken)
    {
        if (!_pending.TryRemove(conversationId, out var entry))
            return;

        var job = entry.Complete();
        _ = ProcessConversationAsync(job, stoppingToken);
    }

    /// <summary>
    /// Scoped servisler oluşturur ve conversation'ın bekleyen mesajlarını tek seferde işler.
    /// </summary>
    private async Task ProcessConversationAsync(AiChatJob job, CancellationToken stoppingToken)
    {
        Interlocked.Increment(ref _inFlightCount);
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var aiChatService = scope.ServiceProvider.GetRequiredService<IAiChatService>();
            var notificationService = scope.ServiceProvider.GetRequiredService<IChatNotificationService>();

            // Mesaj(lar) zaten DB'de; servis yanıtlanmamış kullanıcı mesajlarını geçmişten birleştirir.
            var request = new AiChatRequest(
                ConversationId: job.ConversationId,
                CompanyId: job.CompanyId,
                Message: string.Empty,
                UserId: job.UserId,
                UserMessageId: job.UserMessageId,
                Effort: job.Effort,
                IsVoice: job.IsVoice);

            var response = await aiChatService.SendMessageAsync(request, stoppingToken);

            if (response.Success && response.AssistantMessageId.HasValue)
            {
                await notificationService.NotifyNewMessageAsync(
                    job.ConversationId,
                    new ChatMessageNotification(
                        response.AssistantMessageId.Value,
                        job.ConversationId,
                        response.Response,
                        response.ImageUrl,
                        nameof(AiMessageSource.assistant),
                        false,
                        DateTime.Now));

                _logger.LogInformation("AI yanıtı gönderildi: ConversationId={ConversationId}, Tokens={Tokens}", job.ConversationId, response.TotalTokens);
                return;
            }

            _logger.LogWarning("AI işleme başarısız: ConversationId={ConversationId}, Error={Error}", job.ConversationId, response.Error);

            if (job.UserId.HasValue)
                await notificationService.NotifyUserAsync(job.UserId.Value, "AiChatFailed", new { job.ConversationId, response.Error });
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning("AI işleme kapanış nedeniyle iptal edildi: ConversationId={ConversationId}", job.ConversationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI işleme hatası: ConversationId={ConversationId}", job.ConversationId);
        }
        finally
        {
            Interlocked.Decrement(ref _inFlightCount);
        }
    }

    public override void Dispose()
    {
        foreach (var entry in _pending.Values)
            entry.Complete();

        _pending.Clear();
        base.Dispose();
    }

    /// <summary>
    /// Conversation bazlı debounce durumu. Tüm geçişler kilit altındadır;
    /// Complete() sonrası TryTouch false döner ve çağıran yeni entry oluşturur.
    /// </summary>
    private sealed class ConversationDebounceEntry
    {
        private readonly object _sync = new();
        private CancellationTokenSource? _timerCts;
        private AiChatJob? _lastJob;
        private bool _isCompleted;

        public bool TryTouch(AiChatJob job, TimeSpan delay, Action onElapsed)
        {
            lock (_sync)
            {
                if (_isCompleted)
                    return false;

                _lastJob = job;
                CancelTimer();

                _timerCts = new CancellationTokenSource();
                _ = DelayThenInvokeAsync(delay, _timerCts.Token, onElapsed);
                return true;
            }
        }

        public AiChatJob Complete()
        {
            lock (_sync)
            {
                _isCompleted = true;
                CancelTimer();
                return _lastJob!;
            }
        }

        private void CancelTimer()
        {
            _timerCts?.Cancel();
            _timerCts?.Dispose();
            _timerCts = null;
        }

        private static async Task DelayThenInvokeAsync(TimeSpan delay, CancellationToken token, Action onElapsed)
        {
            try
            {
                await Task.Delay(delay, token);
            }
            catch (OperationCanceledException)
            {
                return; // Yeni mesaj geldi, zamanlayıcı sıfırlandı.
            }

            if (!token.IsCancellationRequested)
                onElapsed();
        }
    }
}
