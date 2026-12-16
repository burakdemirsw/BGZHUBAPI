#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <param name="UserId">Soruyu soran; bilinmiyorsa hafızaya yazılmaz.</param>
/// <param name="ConversationId">Kaydın çıktığı sohbet.</param>
internal sealed record AiMemoryChatContext(Guid? UserId, Guid ConversationId);

/// <summary>
/// AI Sohbet'in hafıza araçları: AI kullanıcının kararını, düzeltmesini ya da tercihini kullanıcı "hatırla" demeden de yazar,
/// aynı konudaki kaydı günceller, vazgeçileni siler (IAiMemoryService). Eklentinin değil sohbetin araçlarıdır (Araç İzinleri'nde
/// yer almaz). Kişisel kayıt sorulmadan yazılır; firma kaydı için model önce kullanıcıya gösterip onay ister (talimatta).
/// </summary>
internal interface IAiMemoryChatTool
{
    /// <summary>Araçların tanımı.</summary>
    IReadOnlyList<OpenAiTool> GetTools();

    bool IsMemoryTool(string toolName);

    /// <summary>Kaydı yazar ya da siler; yapılamayan iş modele başarısız sonuç olarak döner, sohbet turu düşmez.</summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(AiMemoryChatContext context, string toolName, string argumentsJson, CancellationToken cancellationToken = default);
}
