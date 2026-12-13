using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Company;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.ConnectionTest;

/// <summary>
/// Eklentinin kodundan sağlayıcının test sınıfını bulur, kayıtlı bilgilerle çalıştırır ve sonucu şirket eklentisi
/// kaydına yazar. Test, "kullanıma hazır mı" kontrolünü <see cref="IExtensionConnectionTestScope"/> ile atlar.
/// </summary>
public sealed class ExtensionConnectionTestService : IExtensionConnectionTestService
{
    /// <summary>Sağlayıcı bu sürede cevap vermezse test başarısız sayılır; ekran uzun süre beklemez.</summary>
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(45);

    /// <summary>Süre dolduktan sonra sağlayıcıya giden isteğin iptali için tanınan ek süre.</summary>
    private static readonly TimeSpan ProviderCancelDelay = TimeSpan.FromSeconds(5);

    private const int MessageMaxLength = 1000;

    /// <summary>Hata nedeninin ekranda gösterilen en fazla uzunluğu (ham yanıt gövdesi kesilir).</summary>
    private const int ReasonMaxLength = 300;

    private readonly ICompanyExtensionRepository _companyExtensionRepository;
    private readonly IEnumerable<IExtensionConnectionTester> _testers;
    private readonly IEnumerable<IExtensionConnectionReadyHandler> _readyHandlers;
    private readonly IExtensionConnectionTestScope _testScope;
    private readonly ILogger<ExtensionConnectionTestService> _logger;

    public ExtensionConnectionTestService(
        ICompanyExtensionRepository companyExtensionRepository,
        IEnumerable<IExtensionConnectionTester> testers,
        IEnumerable<IExtensionConnectionReadyHandler> readyHandlers,
        IExtensionConnectionTestScope testScope,
        ILogger<ExtensionConnectionTestService> logger)
    {
        _companyExtensionRepository = companyExtensionRepository;
        _testers = testers;
        _readyHandlers = readyHandlers;
        _testScope = testScope;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CompanyExtensionConnectionTestResponse> TestAsync(Guid companyId, Guid extensionId, CancellationToken cancellationToken = default)
    {
        var companyExtension = await _companyExtensionRepository
            .GetWhere(x => x.CompanyId == companyId && x.ExtensionId == extensionId)
            .Include(x => x.Extension)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.CompanyExtensionNotFound;

        if (!companyExtension.IsEnabled)
            throw AppErrors.CompanyExtensionDisabled;

        var code = ExtensionConnectionTestCodes.Resolve(companyExtension.Extension.Code);
        var tester = code is null ? null : _testers.FirstOrDefault(x => x.ProviderCode == code);
        if (tester is null)
            throw AppErrors.ExtensionConnectionTestNotSupported;

        var (isPassed, message) = await RunAsync(tester, companyId, companyExtension.Extension.Name, cancellationToken);

        var testDate = DateTime.Now;
        companyExtension.IsConnectionTestPassed = isPassed;
        companyExtension.ConnectionTestDate = testDate;
        companyExtension.ConnectionTestMessage = message.Length > MessageMaxLength ? message[..MessageMaxLength] : message;
        companyExtension.UpdatedDate = testDate;

        _companyExtensionRepository.Update(companyExtension);
        await _companyExtensionRepository.SaveChangesAsync();

        if (isPassed)
        {
            foreach (var handler in _readyHandlers.Where(x => x.ProviderCode == code))
                handler.OnReady(companyId);
        }

        var isReady = ExtensionConnectionReadiness.IsReady(
            companyExtension.Extension.Code, companyExtension.IsConnectionTestPassed, companyExtension.IsLegacyConnection);

        return new CompanyExtensionConnectionTestResponse(extensionId, isPassed, companyExtension.ConnectionTestMessage, testDate, isReady);
    }

    /// <summary>Testi süre sınırıyla çalıştırır; sağlayıcı hatasını müşterinin okuyacağı mesaja çevirir.</summary>
    private async Task<(bool IsPassed, string Message)> RunAsync(
        IExtensionConnectionTester tester,
        Guid companyId,
        string extensionName,
        CancellationToken cancellationToken)
    {
        // Bazı sağlayıcılar iptali dinlemez (Nebim) ya da iptali kendi hatasına çevirir: süre WaitAsync ile kesin uygulanır,
        // sağlayıcıya giden iptal biraz sonra tetiklenir ki arkada kalan istek de kapansın.
        using var providerCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        providerCancellation.CancelAfter(TestTimeout + ProviderCancelDelay);
        using var scope = _testScope.Begin();
        Task<string>? testTask = null;

        try
        {
            testTask = tester.TestAsync(companyId, providerCancellation.Token);
            var summary = await testTask.WaitAsync(TestTimeout, cancellationToken);
            return (true, string.IsNullOrWhiteSpace(summary) ? $"{extensionName} bağlantısı başarılı." : summary.Trim());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
        {
            // Arkada kalan istek aynı DbContext'i (istek logu) kullanabilir: sonuç yazılmadan önce iptalin işlemesi beklenir.
            if (testTask is not null)
                await Task.WhenAny(testTask, Task.Delay(ProviderCancelDelay + ProviderCancelDelay, CancellationToken.None));

            return (false, $"{extensionName} {TestTimeout.TotalSeconds:0} saniye içinde cevap vermedi. Biraz sonra yeniden deneyin.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Eklenti bağlantı testi: {Provider} adresine ulaşılamadı", tester.ProviderCode);
            return (false, $"{extensionName} adresine ulaşılamadı. Adres bilgisini ve sunucunun açık olduğunu kontrol edin.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Eklenti bağlantı testi başarısız: {Provider}", tester.ProviderCode);
            return (false, $"{extensionName} bağlantısı kurulamadı: {ShortReason(ex.Message)}");
        }
    }

    /// <summary>Sağlayıcı hatası ham yanıt gövdesini (JSON / HTML) taşır; ekranda okunur kalsın diye kısaltılır.</summary>
    private static string ShortReason(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Bilinmeyen hata.";

        var reason = string.Join(' ', message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return reason.Length > ReasonMaxLength ? reason[..ReasonMaxLength].TrimEnd() + "…" : reason;
    }
}
