using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>
/// AI Sohbet'in "bunu hatırla" aracı: kullanıcının söylediği kalıcı kuralı Bilgi Bankası'na yazar. Eklentinin değil sohbetin
/// aracıdır (Araç İzinleri'nde yer almaz); yetki Bilgi Bankası ekranındakiyle aynıdır.
/// </summary>
public interface IKnowledgeBaseChatTool
{
    /// <summary>Aracın tanımı.</summary>
    OpenAiTool GetTool();

    bool IsRememberTool(string toolName);

    /// <summary>
    /// Kuralı kullanıcının şirketine, konuşulan eklentiye bağlı bilgi olarak kaydeder; bir sonraki soruda geçerli olur.
    /// Kaydedilemeyen kural modele başarısız sonuç olarak döner, sohbet turu düşmez.
    /// </summary>
    Task<NebimToolExecutionResponse> ExecuteAsync(Guid? userId, Guid extensionId, string argumentsJson, CancellationToken cancellationToken = default);
}
