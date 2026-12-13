using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI isteğinin hangi anahtarla gideceğini seçer: şirketin kendi anahtarı açıksa o, değilse ortak anahtar.
/// </summary>
public interface ICompanyAiKeyRouter
{
    /// <summary>
    /// İsteği seçilen anahtarla gönderir. OpenAI şirketin anahtarını geçersiz sayarsa (401) istek ortak anahtarla yeniden
    /// gönderilir ki şirketin AI'ı durmasın; harcama limiti gibi diğer hatalarda ortak anahtara geçilmez.
    /// </summary>
    /// <param name="companyId">İsteğin şirketi; bilinmiyorsa ortak anahtar kullanılır.</param>
    /// <param name="url">İsteğin adresi; şirketin anahtarı yalnız OpenAI'ın kendi adresine gönderilir.</param>
    Task<LlmHttpResult> SendAsync(
        Guid? companyId,
        string url,
        string sharedApiKey,
        Func<string, Task<LlmHttpResult>> send,
        CancellationToken cancellationToken = default);

    /// <summary>Şirketin anahtarı değişince bu sunucudaki önbelleği temizler; diğer sunucular süre dolunca görür.</summary>
    void Invalidate(Guid companyId);
}
