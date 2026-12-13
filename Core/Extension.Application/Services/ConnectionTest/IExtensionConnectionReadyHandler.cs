using System;

namespace Extension.Application.Services.ConnectionTest;

/// <summary>Bağlantı testi geçen eklentide yapılacak ek iş (ör. Nebim prosedürlerinin kurulması). Testi bekletmez.</summary>
public interface IExtensionConnectionReadyHandler
{
    /// <summary><see cref="ExtensionConnectionTestCodes"/> kodu.</summary>
    string ProviderCode { get; }

    void OnReady(Guid companyId);
}
