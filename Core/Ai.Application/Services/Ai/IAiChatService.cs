using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;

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
    public record AiChatRequest(
        Guid ConversationId,
        Guid CompanyId,
        string Message,
        Guid? UserId = null,
        string? File = null,
        string? FileType = null,
        Guid? UserMessageId = null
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
    /// AI Chat yanıtı.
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
        string? ExcelUrl = null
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
    /// yalnız ekranda gösterilen ilk kayıtlarıdır.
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
        int? TotalCount = null);

    /// <summary>
    /// Tablo gösterim verisi.
    /// </summary>
    public record AiChatTableData(
        List<string> Columns,
        List<Dictionary<string, string?>> Rows,
        int? TotalRowCount = null,
        bool IsTruncated = false);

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

    /// <summary>
    /// Kalıcı olarak saklanan AI render verisi.
    /// </summary>
    /// <param name="HasExcel">Yanıttaki liste Excel'e aktarılabilir (<paramref name="Export"/> dolu).</param>
    /// <param name="Export">Dışa aktarma isteğinde sunucunun okuduğu çağrı bilgisi.</param>
    public record AiChatRenderPayload(
        string ResponseType,
        List<AiChatContentBlock>? Blocks,
        List<AiChatToolPayload>? ToolPayloads,
        bool HasImage,
        string? ImageUrl,
        bool HasExcel,
        string? ExcelUrl,
        AiChatExportSource? Export = null);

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
