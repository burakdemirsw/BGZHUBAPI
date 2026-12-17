using System;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;

namespace Ai.Application.Services;

/// <summary>
/// Bilgi Bankası'nda "AI ile Yaz": kaydın metnini başlığından uygulamanın AI modeline yazdırır. Hiçbir şey kaydetmez; kullanıcı
/// metni düzeltip kaydı her zamanki gibi ekler. Yalnız kullanıcının ekleyebildiği tipte yazılır (talimat ve politika yalnız
/// Sistem Yöneticisi'ne); şirket token'daki kullanıcıdan alınır, krediye uygulamanın lisansıyla bakılır.
/// </summary>
public interface IKnowledgeBaseDraftService
{
    /// <summary>Başlıktan (varsa kullanıcının notlarından) kayıt metni yazar.</summary>
    Task<DraftKnowledgeBaseEntryResponse> DraftAsync(Guid userId, DraftKnowledgeBaseEntryRequest request, CancellationToken cancellationToken = default);
}
