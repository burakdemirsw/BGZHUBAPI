using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI API ile iletişim kuran istemci servisi.
/// </summary>
public interface IOpenAiClientService
{
    /// <summary>
    /// Sohbet isteğini LLM sağlayıcısına gönderir ve sonucu loglar.
    /// aiProviderId verilirse istemci (OpenAI/Ollama/NVIDIA/Claude) AiProviders.FirmDescription'dan çözülür ve ayarlar o sağlayıcının
    /// AiProviderSettings kayıtlarından okunur; verilmezse veya tanınmazsa AiChatLlm:Provider kullanılır.
    /// Claude cevap veremezse istek OpenAI sağlayıcısına geçer. Ayarlar önbelleklenir; global LLM eşzamanlılık limiti uygulanır.
    /// callOptions: internette arama, düşünme seviyesi, araçların kapatılması; verilmezse modelin kendi ayarları geçerlidir.
    /// </summary>
    Task<OpenAiCallResult> SendChatCompletionAsync(
        string? instructions,
        List<OpenAiInputItem> input,
        List<OpenAiTool>? tools = null,
        AiRequestLogContext? logContext = null,
        IReadOnlyList<string>? modelCandidates = null,
        Guid? aiProviderId = null,
        AiCallOptions? callOptions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sistem prompt'u, chat geçmişi ve yeni mesajı OpenAI Responses API formatına dönüştürür.
    /// chatHistory, bu turda yanıtlanacak kullanıcı mesajlarını içermemelidir; newMessage ayrıca eklenir.
    /// newMessageFileParts: soruya eklenen dosyalar; verilirse newMessageFile okunmaz.
    /// </summary>
    (string? Instructions, List<OpenAiInputItem> Input) BuildOpenAiMessages(
        string systemPrompt,
        List<ChatHistoryItem> chatHistory,
        string newMessage,
        string? newMessageFile = null,
        string? newMessageFileType = null,
        IReadOnlyList<OpenAiContentPart>? newMessageFileParts = null);
}
