#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI yönetim API'si. Hata durumunda OpenAI'ın mesajını taşıyan AppException (AI_041) atar; istekler tekrar
/// denenmez, çünkü tekrar edilen açma isteği ikinci bir proje / anahtar oluşturur.
/// </summary>
public interface IOpenAiAdminClient
{
    /// <summary>Yönetici anahtarı tanımlı mı.</summary>
    bool IsConfigured { get; }

    Task<OpenAiProject> CreateProjectAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Proje var ve arşivlenmemiş mi.</summary>
    Task<bool> IsProjectActiveAsync(string projectId, CancellationToken cancellationToken = default);

    /// <summary>Projede servis hesabı ve anahtarını açar; anahtarın açık değeri yalnız bu yanıtta gelir.</summary>
    Task<OpenAiServiceAccountKey> CreateServiceAccountKeyAsync(string projectId, string name, CancellationToken cancellationToken = default);

    /// <summary>Servis hesabını ve anahtarlarını siler; zaten yoksa sorun sayılmaz.</summary>
    Task DeleteServiceAccountAsync(string projectId, string serviceAccountId, CancellationToken cancellationToken = default);

    /// <summary>Projenin aylık limiti; yoksa null.</summary>
    Task<OpenAiSpendLimit?> GetSpendLimitAsync(string projectId, CancellationToken cancellationToken = default);

    /// <summary>Aylık limiti koyar; null ise kaldırır.</summary>
    Task SetSpendLimitAsync(string projectId, decimal? monthlyLimitUsd, CancellationToken cancellationToken = default);

    /// <summary>Projeye verilen andan bugüne yazılan maliyet (USD); OpenAI maliyeti UTC gün bazında verir.</summary>
    Task<decimal> GetProjectCostAsync(string projectId, DateTime fromUtc, CancellationToken cancellationToken = default);
}

public sealed record OpenAiProject(string Id, string Name);

public sealed record OpenAiServiceAccountKey(string ServiceAccountId, string ApiKey)
{
    // Kayıt loga yazılırsa anahtar görünmesin
    public override string ToString() => $"{nameof(OpenAiServiceAccountKey)} {{ {nameof(ServiceAccountId)} = {ServiceAccountId} }}";
}

public sealed record OpenAiSpendLimit(decimal MonthlyLimitUsd, bool IsEnforcing);
