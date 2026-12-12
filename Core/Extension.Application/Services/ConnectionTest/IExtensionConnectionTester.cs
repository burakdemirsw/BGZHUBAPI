using System;
using System.Threading;
using System.Threading.Tasks;

namespace Extension.Application.Services.ConnectionTest;

/// <summary>Bir sağlayıcının bağlantı testi: kayıtlı bilgilerle küçük, yalnız okuyan bir istek atar.</summary>
public interface IExtensionConnectionTester
{
    /// <summary><see cref="ExtensionConnectionTestCodes"/>'taki sağlayıcı kodu.</summary>
    string ProviderCode { get; }

    /// <summary>
    /// Bağlantıyı dener. Başarıda müşteriye gösterilecek kısa özeti döner; bilgiler yanlışsa ya da sağlayıcıya
    /// ulaşılamazsa hata fırlatır (mesajı müşteriye gösterilir).
    /// </summary>
    Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken);
}
