using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Presence;

namespace Application.Services;

/// <summary>
/// Aktif Kullanıcılar ekranı: paneli şu anda açık olan kullanıcılar (bütün şirketler)
/// </summary>
public interface IActiveUserService
{
    /// <summary>
    /// Bağlı kullanıcılar, son hareketi en yeni olan önce
    /// </summary>
    Task<List<ActiveUserResponse>> GetListAsync(CancellationToken cancellationToken = default);
}
