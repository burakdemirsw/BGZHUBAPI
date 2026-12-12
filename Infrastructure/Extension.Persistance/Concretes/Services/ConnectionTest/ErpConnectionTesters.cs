using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Nebim;

namespace Extension.Persistance.Concretes.Services.ConnectionTest;

/// <summary>
/// Nebim: Integrator'a kayıtlı veritabanı / kullanıcı bilgileriyle oturum açar. Kullanıcı ya da şifre yanlışsa,
/// Integrator adresi cevap vermezse hata verir.
/// </summary>
public sealed class NebimConnectionTester(INebimIntegratorService service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Nebim;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.ConnectAsync(companyId, cancellationToken);
        return "Nebim'e bağlanıldı, oturum açılabiliyor.";
    }
}
