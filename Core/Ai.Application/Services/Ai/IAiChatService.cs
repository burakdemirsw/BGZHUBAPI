using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.Report;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI Chat servisi - OpenAI ile sohbet işlemleri için.
    /// </summary>
    public interface IAiChatService
    {
        /// <summary>
        /// Müşteri mesajını AI'a gönderir ve yanıt alır (senkron akış).
        /// Global eşzamanlılık limiti ve konuşma bazlı kilit uygulanır.
        /// </summary>
        /// <param name="request">Chat isteği</param>
        /// <param name="cancellationToken">İptal token'ı</param>
        /// <returns>AI yanıtı</returns>
        Task<AiChatResponse> SendMessageAsync(AiChatRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kullanıcı mesajını kaydeder ve AI işlemesini arka plan kuyruğuna bırakır (asenkron akış).
        /// Yanıt üretildiğinde IChatNotificationService üzerinden bildirilir.
        /// </summary>
        /// <param name="request">Chat isteği</param>
        /// <param name="cancellationToken">İptal token'ı</param>
        /// <returns>Kuyruğa alınan mesaj bilgisi</returns>
        Task<AiChatEnqueueResponse> EnqueueMessageAsync(AiChatRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Ürün arama (AI function tool için).
        /// </summary>
        /// <param name="request">Arama kriterleri</param>
        /// <returns>Bulunan ürünler</returns>
        Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request);
    }

    /// <summary>
    /// AI Chat isteği.
    /// UserMessageId dolu ise kullanıcı mesajı zaten kaydedilmiştir; servis yeni mesaj oluşturmaz,
    /// yanıtlanmamış tüm kullanıcı mesajlarını geçmişten okuyarak tek turda işler.
    /// </summary>
    /// <param name="Effort">Kullanıcının seçtiği düşünme düzeyi (AiAnswerEfforts); boşsa şirketin AI Ayarları'ndaki.</param>
    /// <param name="AttachmentIds">Soruya eklenen, önceden yüklenmiş dosyalar; mesaj kaydedilince ona bağlanır.</param>
    /// <param name="IsVoice">Soru sesli sohbetten geldi; cevap sesli okunacağı için konuşur gibi ve kısa başlar.</param>
    public record AiChatRequest(
        Guid ConversationId,
        Guid CompanyId,
        string Message,
        Guid? UserId = null,
        string? File = null,
        string? FileType = null,
        Guid? UserMessageId = null,
        string? Effort = null,
        IReadOnlyList<Guid>? AttachmentIds = null,
        bool IsVoice = false
    )
    {
        /// <summary>
        /// Kullanıcı mesajının daha önce kaydedilip kaydedilmediğini belirtir.
        /// </summary>
        public bool IsMessagePersisted => UserMessageId.HasValue;
    }

    /// <summary>
    /// Kuyruğa alınan chat isteğinin özeti.
    /// </summary>
    public record AiChatEnqueueResponse(
        Guid ConversationId,
        Guid UserMessageId,
        DateTime EnqueuedAt);

    /// <summary>
    /// AI Chat yanıtı. <c>Summary</c>: cevabın adımları, süresi ve durdurulup durdurulmadığı; başarısız yanıtta null.
    /// </summary>
    public record AiChatResponse(
        bool Success,
        string? Response,
        string? Error,
        string? Model,
        int? InputTokens,
        int? OutputTokens,
        int? TotalTokens,
        decimal? CostUsd,
        Guid? UserMessageId = null,
        Guid? AssistantMessageId = null,
        Guid? AiMessageId = null,
        string ResponseType = "text",
        List<AiChatContentBlock>? Blocks = null,
        List<AiChatToolPayload>? ToolPayloads = null,
        bool HasImage = false,
        string? ImageUrl = null,
        bool HasExcel = false,
        string? ExcelUrl = null,
        List<string>? FollowUpQuestions = null,
        List<AiAnswerSource>? Sources = null,
        AiChatRunSummary? Summary = null
    )
    {
        /// <summary>
        /// Başarısız yanıt üretir. Token/maliyet alanları isteğe bağlıdır.
        /// </summary>
        public static AiChatResponse Failure(
            string? error,
            string? model = null,
            int? inputTokens = null,
            int? outputTokens = null,
            int? totalTokens = null,
            decimal? costUsd = null,
            Guid? userMessageId = null)
            => new(false, null, error, model, inputTokens, outputTokens, totalTokens, costUsd, userMessageId);
    }

    /// <summary>
    /// Frontend'in render edeceği içerik bloğu. <c>TotalCount</c>: sipariş bloğunda bulunan toplam kayıt; <c>Orders</c> bunun
    /// yalnız ekranda gösterilen ilk kayıtlarıdır. <c>SavedReportId</c>: rapor bloğunda adıyla açılan kayıtlı rapor.
    /// </summary>
    public record AiChatContentBlock(
        string Type,
        string? Title = null,
        int Order = 0,
        string? Text = null,
        AiChatTableData? Table = null,
        List<AiChatImageData>? Images = null,
        List<MarketplaceOrderCard>? Orders = null,
        List<CargoTrackingCard>? Cargos = null,
        int? TotalCount = null,
        Guid? SavedReportId = null);

    /// <summary>
    /// Tablo gösterim verisi. <c>Totals</c>: özel raporun genel toplam satırı. <c>Chart</c>: tablonun grafiği; çizilemiyorsa null.
    /// </summary>
    public record AiChatTableData(
        List<string> Columns,
        List<Dictionary<string, string?>> Rows,
        int? TotalRowCount = null,
        bool IsTruncated = false,
        Dictionary<string, string?>? Totals = null,
        AiChatChartData? Chart = null);

    /// <summary>Tablonun grafiği. Ekranda tek ölçü çizilir, birden çok ölçü varsa kullanıcı seçer.</summary>
    /// <param name="Kind"><c>line</c> (zaman, eksik dönemler doldurulmuş), <c>column</c> (zaman) ya da <c>bar</c> (ad).</param>
    /// <param name="TotalCount">Sonuçtaki kayıt adedi; grafikte yalnız ilk kayıtlar varsa <paramref name="Labels"/> sayısından büyüktür.</param>
    /// <param name="IsOpen">Cevap tablo yerine grafikle açılır.</param>
    public record AiChatChartData(string Kind, List<string> Labels, List<AiChatChartSeries> Series, int TotalCount, bool IsOpen = false);

    public record AiChatChartSeries(string Name, List<decimal?> Values);

    /// <summary>
    /// Görsel gösterim verisi.
    /// </summary>
    public record AiChatImageData(
        string Url,
        string? Caption = null,
        string? Alt = null);

    /// <summary>
    /// Çalışan tool'un özeti. <c>ResponseJson</c> yeni mesajlarda boştur; yalnız eski kayıtlarda ham yanıt bulunur.
    /// </summary>
    public record AiChatToolPayload(
        bool Success,
        string ToolName,
        string QueryKey,
        string RouteType,
        string? ResponseJson,
        int? RowCount,
        int? DurationMs,
        string? Error);

    /// <summary>
    /// Yanıttaki listenin Excel'e aktarılırken yeniden okunması için gereken çağrı bilgisi.
    /// </summary>
    /// <param name="Arguments">Aracın çağrı argümanları (JSON); liste günlere bölünerek okunduysa birden çok.</param>
    public record AiChatExportSource(string ToolName, string RouteType, List<string> Arguments);

    /// <summary>Yanıttaki özel rapor; kaydedilirken ve Excel'e aktarılırken sunucu tarifi buradan okur.</summary>
    /// <param name="SavedReportId">Yanıtta açılan kayıtlı rapor; yeni hazırlanan raporda null.</param>
    public record AiChatReport(string Title, AiReportDefinition Definition, Guid? SavedReportId = null);

    /// <summary>
    /// Kalıcı olarak saklanan AI render verisi.
    /// </summary>
    /// <param name="HasExcel">Yanıttaki liste Excel'e aktarılabilir (<paramref name="Export"/> dolu).</param>
    /// <param name="Export">Dışa aktarma isteğinde sunucunun okuduğu çağrı bilgisi.</param>
    /// <param name="Report">Yanıttaki özel raporun tarifi.</param>
    /// <param name="FollowUpQuestions">Cevabın altında düğme olarak gösterilen devam soruları; yoksa null.</param>
    /// <param name="Sources">Cevabın dayandığı internet sayfaları; yoksa null.</param>
    /// <param name="Summary">Cevabın nasıl hazırlandığı; adımların kaydedilmediği eski cevaplarda null.</param>
    /// <param name="Memories">Cevap hazırlanırken hafızada yapılan değişiklikler; yoksa null.</param>
    public record AiChatRenderPayload(
        string ResponseType,
        List<AiChatContentBlock>? Blocks,
        List<AiChatToolPayload>? ToolPayloads,
        bool HasImage,
        string? ImageUrl,
        bool HasExcel,
        string? ExcelUrl,
        AiChatExportSource? Export = null,
        AiChatReport? Report = null,
        List<string>? FollowUpQuestions = null,
        List<AiAnswerSource>? Sources = null,
        AiChatRunSummary? Summary = null,
        List<AiChatMemoryNote>? Memories = null);

    /// <summary>
    /// Ürün arama isteği (AI function tool).
    /// </summary>
    public record ProductSearchRequest(
        Guid CompanyId,
        string? ItemCode = null,
        string? Barcode = null,
        string? Name = null,
        string? Color = null,
        string? Size = null,
        string? Category = null,
        string? ProductUrl = null,
        int MaxResults = 10
    );

    /// <summary>
    /// Ürün arama sonucu.
    /// </summary>
    public record ProductSearchResult(
        bool Success,
        string? Error,
        List<ProductSearchItem>? Products
    );

    /// <summary>
    /// Arama sonucunda dönen ürün bilgisi.
    /// </summary>
    public record ProductSearchItem(
        Guid Id,
        string ProductCode,
        string Name,
        string? ItemCode,
        string? Barcode,
        string? Brand,
        string? Category,
        string? Color,
        string? Size,
        decimal? Price,
        decimal? SalePrice,
        string? Currency,
        string? Availability,
        string? ImageUrl,
        string? ProductUrl,
        int Stock,
        List<string>? AdditionalImages = null
    );
}
