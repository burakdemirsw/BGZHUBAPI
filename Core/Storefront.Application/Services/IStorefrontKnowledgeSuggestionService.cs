using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;

namespace Storefront.Application.Services;

/// <summary>Panel: seçilen sohbetlerden AI ile Bilgi Bankası önerisi çıkarma.</summary>
public interface IStorefrontKnowledgeSuggestionService
{
    /// <summary>
    /// Sohbetleri mevcut Bilgi Bankası kayıtlarıyla birlikte inceletir ve önerileri döner. Hiçbir şey kaydetmez: kullanıcının
    /// onayladığı öneri KnowledgeBase/create ile eklenir. Başka şirketin sohbeti yok sayılır.
    /// </summary>
    Task<SuggestStorefrontKnowledgeResponse> SuggestAsync(Guid userId, SuggestStorefrontKnowledgeRequest request, CancellationToken cancellationToken = default);
}
