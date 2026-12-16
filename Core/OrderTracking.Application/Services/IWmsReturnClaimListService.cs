using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using OrderTracking.Application.DTOs.Return;

namespace OrderTracking.Application.Services
{
    /// <summary>Personel ekranındaki İade Talepleri listesi. Kullanıcı yalnız erişebildiği şirketin taleplerini okur.</summary>
    public interface IWmsReturnClaimListService
    {
        /// <summary>Şirketin iade talepleri, en yeni önce; arama ve süzgeçler <see cref="WmsReturnClaimListRequest"/>'tedir.</summary>
        Task<PagedResult<WmsReturnClaimRowResponse>> GetPagedAsync(
            Guid userId,
            WmsReturnClaimListRequest request,
            CancellationToken cancellationToken = default);
    }
}
