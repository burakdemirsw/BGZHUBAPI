using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Application.Services
{
    /// <summary>
    /// AI Chat servisi - OpenAI ile sohbet işlemleri için.
    /// </summary>
    public interface IAiChatService
    {
        /// <summary>
        /// Müşteri mesajını AI'a gönderir ve yanıt alır.
        /// </summary>
        /// <param name="request">Chat isteği</param>
        /// <returns>AI yanıtı</returns>
        Task<AiChatResponse> SendMessageAsync(AiChatRequest request);

        /// <summary>
        /// Ürün arama (AI function tool için).
        /// </summary>
        /// <param name="request">Arama kriterleri</param>
        /// <returns>Bulunan ürünler</returns>
        Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request);
    }

    /// <summary>
    /// AI Chat isteği.
    /// </summary>
    public record AiChatRequest(
        Guid ConversationId,
        Guid CompanyId,
        string Message,
        Guid? UserId = null,
        Guid? AssistantId = null,
        string? File = null,
        string? FileType = null
    );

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
        Guid? AiMessageId = null
    );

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
