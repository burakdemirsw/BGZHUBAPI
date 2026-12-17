using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Nebim;

namespace Extension.Persistance.Concretes.Services.ConnectionTest;

/// <summary>
/// Nebim: kayıtlı bilgilerle Integrator'da oturum açar ya da (Integrator yoksa) Nebim veritabanına bağlanır. Kullanıcı ya da
/// şifre yanlışsa, adres cevap vermezse hata verir.
/// </summary>
public sealed class NebimConnectionTester(INebimClient service) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Nebim;

    public async Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await service.ConnectAsync(companyId, cancellationToken);
        return "Nebim'e bağlanıldı, oturum açılabiliyor.";
    }
}
