using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// Şirketin Nebim'ine erişim. Yol (Nebim Integrator ya da doğrudan SQL Server) ve bağlantı bilgileri şirketin "nebim"
/// extension ayarlarından okunur; çağıran hangi yolun kullanıldığını bilmez.
/// </summary>
public interface INebimClient
{
    /// <summary>
    /// Kayıtlı bilgilerle Nebim'e bağlanılabildiğini doğrular; bağlanılamazsa hata verir.
    /// </summary>
    Task ConnectAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// JSON içeriği Nebim'e kaydeder (sipariş, fatura vb.) ve ham yanıtı döner. Yalnız Integrator'la yapılır: kayıt kurallarını
    /// Nebim uygular, SQL bağlantısıyla Nebim'e kayıt yazılmaz.
    /// </summary>
    Task<string> PostAsync(Guid companyId, string content, string operationName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nebim tarafında tanımlı sorguyu (ProcName) parametreleriyle çalıştırır; satırları JSON dizisi olarak döner.
    /// </summary>
    Task<string> RunProcAsync(Guid companyId, NebimRunProcRequest request, CancellationToken cancellationToken = default);
}
