using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.Ai;

namespace Ai.Application.Services;

/// <summary>
/// NVIDIA NIM (OpenAI uyumlu) API istemcisi. Bağlantı SQL'den çözülür: sağlayıcı AiProviders (FirmDescription'ında
/// "nvidia" geçen), api_key/api_url/timeout_seconds AiProviderSettings, modeller AiModels, temperature/top_p AiModelSettings.
/// aiProviderId verilmezse ilk aktif NVIDIA sağlayıcısı kullanılır; AiChatLlm:Nvidia yalnızca yedek değerdir.
/// </summary>
public interface INvidiaService
{
    /// <summary>
    /// Chat completion isteği gönderir. Model verilirse sağlayıcının AiModels kayıtlarında tanımlı olmalıdır; verilmezse
    /// en yüksek öncelikli model kullanılır. Sağlayıcı/anahtar/model yoksa veya NVIDIA hata dönerse AppException fırlatır.
    /// </summary>
    Task<NvidiaChatCompletionResponse> CreateChatCompletionAsync(
        NvidiaChatCompletionRequest request,
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Chat completion isteği gönderir ve ham HTTP bilgisi + maliyetle birlikte sonucu döner; hata durumunda exception fırlatmaz.
    /// AI chat akışı (OpenAiClientService) loglama ve model fallback için bu metodu kullanır.
    /// </summary>
    Task<NvidiaChatCompletionResult> SendChatCompletionAsync(
        NvidiaChatCompletionRequest request,
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// NVIDIA'da erişilebilen modelleri listeler (GET /v1/models); sağlayıcının AiModels kayıtlarında olanlar IsRegistered ile işaretlenir.
    /// </summary>
    Task<List<NvidiaModelResponse>> GetModelsAsync(
        Guid? aiProviderId = null,
        CancellationToken cancellationToken = default);
}
