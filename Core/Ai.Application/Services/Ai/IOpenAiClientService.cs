using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;
using Ai.Domain.Entities;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI API ile iletişim kuran istemci servisi.
/// </summary>
public interface IOpenAiClientService
{
    /// <summary>
    /// Sohbet isteğini LLM sağlayıcısına gönderir ve sonucu loglar.
    /// aiProviderId verilirse istemci (OpenAI/Ollama/NVIDIA) AiProviders.FirmDescription'dan çözülür ve ayarlar o sağlayıcının
    /// AiProviderSettings kayıtlarından okunur; verilmezse veya tanınmazsa AiChatLlm:Provider kullanılır.
    /// Ayarlar önbelleklenir; global LLM eşzamanlılık limiti uygulanır.
    /// </summary>
    Task<OpenAiCallResult> SendChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null,
        IReadOnlyList<string>? modelCandidates = null,
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prompt listesi, chat geçmişi ve yeni mesajı OpenAI Responses API formatına dönüştürür.
    /// chatHistory, bu turda yanıtlanacak kullanıcı mesajlarını içermemelidir; newMessage ayrıca eklenir.
    /// </summary>
    (string? Instructions, List<OpenAiInputItem> Input) BuildOpenAiMessages(
        List<Prompt> prompts,
        List<ChatHistoryItem> chatHistory,
        string newMessage,
        string? newMessageFile = null,
        string? newMessageFileType = null);
}
