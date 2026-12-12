using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Company;

namespace Extension.Application.Services.ConnectionTest;

/// <summary>Şirket eklentisinin bağlantı testini çalıştırır ve sonucu <c>dbo.CompanyExtensions</c>'a yazar.</summary>
public interface IExtensionConnectionTestService
{
    /// <summary>
    /// Kayıtlı bilgilerle sağlayıcıya bağlanmayı dener. Bağlanılamaması hata değil sonuçtur (<c>IsPassed</c> false);
    /// eklenti şirkette yoksa, kapalıysa ya da testi yoksa <c>AppException</c> fırlatır.
    /// </summary>
    Task<CompanyExtensionConnectionTestResponse> TestAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default);
}
