using System;
using Extension.Application.Services.ConnectionTest;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>Nebim bağlantısı çalışınca AI Sohbet'in prosedürlerini arka planda kurar.</summary>
public sealed class NebimConnectionReadyHandler(NebimProcedureSetupQueue queue) : IExtensionConnectionReadyHandler
{
    public string ProviderCode => ExtensionConnectionTestCodes.Nebim;

    public void OnReady(Guid companyId) => queue.EnqueueAutomatic(companyId);
}
