#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.ReleaseNote;

namespace Application.Services
{
    /// <summary>
    /// Sürüm notları (dbo.ReleaseNotes): Sürüm Notları sayfası okur, Sistem Yöneticisi düzeltir, yayın aracı yazar.
    /// </summary>
    public interface IReleaseNoteService
    {
        /// <summary>
        /// Notları yeniden eskiye (sürüm numarasına göre) döner; target boşsa iki uygulamanın da notları.
        /// </summary>
        Task<List<ReleaseNoteResponse>> GetListAsync(ReleaseNoteListRequest request);

        /// <summary>
        /// Panelden not ekler ya da düzeltir; not panelde düzenlendi olarak işaretlenir ve yayın aracı onu değiştirmez.
        /// Aynı uygulamada aynı sürümün ikinci notu eklenemez.
        /// </summary>
        Task<ReleaseNoteResponse> SaveAsync(SaveReleaseNoteRequest request);

        /// <summary>
        /// Notu silindi olarak işaretler; listede görünmez, yayın aracı dosyasından yeniden eklemez.
        /// </summary>
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Yayın aracının gönderdiği not dosyalarını yazar: olmayan eklenir, değişen güncellenir; panelden düzeltilen,
        /// silinen ve boş not ("Bu sürüm için değişiklik notu yazılmadı.") atlanır.
        /// </summary>
        Task<ReleaseNoteSyncResult> SyncFromDeployAsync(string target, IReadOnlyList<DeployReleaseNote> notes);
    }
}
