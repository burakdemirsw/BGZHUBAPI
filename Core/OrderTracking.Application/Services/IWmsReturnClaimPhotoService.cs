using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>Müşterinin iade talebine eklediği ürün fotoğrafları.</summary>
    public interface IWmsReturnClaimPhotoService
    {
        /// <summary>
        /// Satırın fotoğraflarını doğrular ve küçültülmüş JPEG'e çevirir (konum gibi gömülü bilgiler atılır). Neden fotoğraf
        /// istemiyorsa gönderilenler yok sayılır; fotoğraf zorunluysa ve yoksa hata fırlatılır.
        /// </summary>
        IReadOnlyList<byte[]> Prepare(
            WmsReturnClaimPolicyDto policy,
            string? reasonCode,
            string? productName,
            IReadOnlyList<string>? base64Photos);

        /// <summary>
        /// Fotoğrafları dosya deposuna ve talebe yazar. Dosya deposuna ulaşılamazsa istisna fırlatılır; çağıran talebi kesmez.
        /// </summary>
        Task StoreAsync(
            Guid companyId,
            Guid claimId,
            IReadOnlyCollection<(Guid LineId, IReadOnlyList<byte[]> Photos)> lines,
            CancellationToken cancellationToken = default);

        /// <summary>Talebin fotoğraf adresleri, satır kimliğine göre.</summary>
        Task<ILookup<Guid, string>> GetUrlsAsync(Guid claimId, CancellationToken cancellationToken = default);

        /// <summary>Talebin dosya deposundaki dosyalarının kimlikleri; talep silinmeden önce okunur.</summary>
        Task<List<string>> GetFileIdsAsync(Guid claimId, CancellationToken cancellationToken = default);

        /// <summary>Dosyaları depodan siler; silinemeyen dosya loglanır, hata fırlatılmaz.</summary>
        Task DeleteFilesAsync(IReadOnlyCollection<string> fileIds, CancellationToken cancellationToken = default);
    }
}
