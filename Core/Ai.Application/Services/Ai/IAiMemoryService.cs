#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.Services
{
    /// <summary>
    /// AI hafızası: AI'ın kullanıcının kararından, düzeltmesinden ya da tercihinden yazdığı notlar (ortak Bilgi Bankası tablosunda
    /// MemoryScope'lu kayıt). Firma hafızasını kullanıcının şirketindeki herkes görür ve değiştirir (Bilgi Bankası'ndaki şirket
    /// bilgisiyle aynı kural); kişisel hafızayı yalnız sahibi görür ve değiştirir. Başka şirketin ya da başkasının kişisel
    /// kaydı bulunamadı sayılır.
    /// </summary>
    public interface IAiMemoryService
    {
        /// <summary>Kullanıcının şirketinin firma hafızası ve kendi kişisel hafızası (son güncellenen önce).</summary>
        Task<List<AiMemoryResponse>> GetListAsync(Guid userId, AiMemoryAppRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kaydı günceller.</summary>
        Task<AiMemoryResponse> UpdateAsync(Guid userId, Guid id, UpdateAiMemoryRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kaydı siler.</summary>
        Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

        /// <summary>Sohbetten yazılan kayıt: aynı kapsamda aynı başlıkta kayıt varsa güncellenir, yoksa eklenir.</summary>
        Task<AiMemorySaveResult> SaveAsync(SaveAiMemoryCommand command, CancellationToken cancellationToken = default);

        /// <summary>Sohbetten silinen kayıt; kapsam + başlıkla bulunur, bulunamazsa null.</summary>
        Task<AiMemoryResponse?> ForgetAsync(ForgetAiMemoryCommand command, CancellationToken cancellationToken = default);

        /// <summary>
        /// AI'a verilecek aktif kayıtlar: şirketin firma hafızası ve (kullanıcı biliniyorsa) kullanıcının kişisel hafızası; her
        /// kapsamda son güncellenenlerden sınır kadarı.
        /// </summary>
        Task<IReadOnlyList<AiMemoryPromptEntry>> GetPromptEntriesAsync(Guid companyId, Guid? userId, string appCode, CancellationToken cancellationToken = default);
    }
}
