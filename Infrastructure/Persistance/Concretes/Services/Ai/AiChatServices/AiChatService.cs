using System;
using System.Threading.Tasks;
using Application.Services;

namespace Persistance.Concretes.Services.Ai.AiChatServices
{
    /// <summary>
    /// AI Chat servisi - iskelet implementasyon.
    /// Nebim odakl� yeni AI Chatbot ak��� bu s�n�f �zerine in�a edilecek.
    /// </summary>
    public class AiChatService : IAiChatService
    {
        public Task<AiChatResponse> SendMessageAsync(AiChatRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var response = new AiChatResponse(
                Success: false,
                Response: null,
                Error: "AI chat servisi hen�z yap�land�r�lmad�.",
                Model: null,
                InputTokens: null,
                OutputTokens: null,
                TotalTokens: null,
                CostUsd: null);

            return Task.FromResult(response);
        }

        public Task<ProductSearchResult> SearchProductsAsync(ProductSearchRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var result = new ProductSearchResult(
                Success: false,
                Error: "�r�n arama servisi hen�z yap�land�r�lmad�.",
                Products: null);

            return Task.FromResult(result);
        }
    }
}
