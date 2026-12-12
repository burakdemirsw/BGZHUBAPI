using System;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI isteğinin loglanması için gerekli bağlam bilgileri.
/// Source isteği başlatan ekranı / işi (<see cref="AiRequestSources"/>), SourceRecordId o işin kaydını (ör. pazaryeri
/// sorusu) taşır; şirket bazlı raporlarda AI Sohbet ile Soru &amp; Cevap bu alanlarla ayrılır.
/// </summary>
public record AiRequestLogContext(
    Guid CompanyId,
    Guid? UserId = null,
    Guid? ConversationId = null,
    Guid? AssistantId = null,
    string? Provider = null,
    bool IsFallbackAttempt = false,
    string? FallbackFromProvider = null,
    string? Source = null,
    Guid? SourceRecordId = null);
