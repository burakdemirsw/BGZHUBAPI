using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// AI Sohbet'in okuma prosedürlerinin müşterinin Nebim veritabanına kurulması (Nebim hazırlığı): durum, başlatma ve Nebim
/// sorumlusunun çalıştıracağı dosya. Kurulum arka planda yürür.
/// </summary>
public interface INebimProcedureSetupService
{
    /// <summary>Kullanıcının şirketindeki son durum.</summary>
    Task<NebimProcedureSetupResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Kontrolü ve kurulumu sıraya alır.</summary>
    Task<NebimProcedureSetupResponse> StartAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <param name="isFull"><c>true</c>: kurucu ve bütün prosedürler tek dosyada; <c>false</c>: yalnız kurucu.</param>
    NebimProcedureScriptResponse GetScript(bool isFull);

    /// <summary>Şirketin Nebim'ine eksik ve eski prosedürleri kurar, sonucu kaydeder.</summary>
    Task RunAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Nebim bağlantısı çalışan ama bu sürümün prosedürleri kurulmamış şirketler.</summary>
    Task<List<Guid>> GetOutdatedCompanyIdsAsync(CancellationToken cancellationToken = default);
}
