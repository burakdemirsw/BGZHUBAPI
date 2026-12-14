using System;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Return;

namespace Wms.Application.Services
{
    /// <summary>Şirketin iade kuralları: değişim, fotoğraf, hediye çeki ve otomatik onay.</summary>
    public interface IWmsReturnClaimPolicyService
    {
        /// <summary>Kuralları iade akışı için okur; kaydı yoksa <see cref="WmsReturnClaimPolicyDto.Default"/>. Yetki denetlemez.</summary>
        Task<WmsReturnClaimPolicyDto> ReadAsync(Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Kuralları ayar ekranı için okur; kullanıcının şirkete erişimi denetlenir.</summary>
        Task<WmsReturnClaimPolicyDto> GetAsync(Guid userId, Guid companyId, CancellationToken cancellationToken = default);

        /// <summary>Kuralların tamamını kaydeder ve kaydedilen hâlini döner.</summary>
        Task<WmsReturnClaimPolicyDto> SaveAsync(
            Guid userId,
            SaveWmsReturnClaimPolicyRequest request,
            CancellationToken cancellationToken = default);
    }
}
