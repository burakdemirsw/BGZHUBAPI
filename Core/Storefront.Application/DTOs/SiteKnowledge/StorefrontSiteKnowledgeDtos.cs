using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.SiteKnowledge;

/// <summary>
/// Bilgi Bankası'nın doldurulacağı site. Url: firmanın sitesi ("www.ornek.com" yeter) ya da doğrudan bir bilgi sayfası;
/// verilen sayfa her durumda okunur. Şirket oturumdaki kullanıcıdan, hangi sayfaların okunacağı asistanın çalışma şeklinden
/// çözülür.
/// </summary>
public record SuggestStorefrontSiteKnowledgeRequest(string? Url);

/// <summary>Okunan sayfa.</summary>
public record StorefrontSitePageResponse(string Title, string Url);

/// <summary>
/// Kaydedilmemiş bilgi. TypeId: önerilen bilgi tipi (boşsa varsayılan tip). Conflict dolu: Bilgi Bankası'nda ya da sitenin
/// kendi içinde aynı konuda farklı bilgi var, kısa açıklaması. Page: bilginin alındığı sayfa.
/// </summary>
public record StorefrontSiteKnowledgeItemResponse(
    Guid? TypeId,
    string Title,
    string Content,
    string? Conflict,
    StorefrontSitePageResponse Page);

/// <summary>Pages: okunan sayfalar; Items: Bilgi Bankası'nda olmayan ya da farklı yazan bilgiler.</summary>
public record SuggestStorefrontSiteKnowledgeResponse(
    IReadOnlyList<StorefrontSitePageResponse> Pages,
    IReadOnlyList<StorefrontSiteKnowledgeItemResponse> Items);

/// <summary>Sitenin okunan sayfası, düz metin olarak.</summary>
public record StorefrontSitePage(string Title, string Url, string Text);
