using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Company;

namespace Extension.Application.Services
{
    /// <summary>
    /// AI Sohbet'in "Neler yapabilirim?" listesi: eklenti başına özet, not ve özellikler. Bütün şirketlerde ortaktır;
    /// yetki (yalnız Sistem Yöneticisi değiştirir) controller'dadır.
    /// </summary>
    public interface IExtensionChatFeatureService
    {
        /// <summary>Bütün eklentiler (ada göre) ve özellikleri (sıraya göre, pasifler dahil).</summary>
        Task<List<ExtensionChatCapabilitiesResponse>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>Özellik ekler.</summary>
        Task<ExtensionChatFeatureResponse> CreateAsync(CreateExtensionChatFeatureRequest request, CancellationToken cancellationToken = default);

        /// <summary>Özelliği günceller.</summary>
        Task<ExtensionChatFeatureResponse> UpdateAsync(UpdateExtensionChatFeatureRequest request, CancellationToken cancellationToken = default);

        /// <summary>Özelliği siler.</summary>
        Task DeleteAsync(ExtensionChatFeatureIdRequest request, CancellationToken cancellationToken = default);

        /// <summary>Eklentinin özetini ve notunu yazar.</summary>
        Task<ExtensionChatCapabilitiesResponse> UpdateSummaryAsync(UpdateExtensionChatSummaryRequest request, CancellationToken cancellationToken = default);
    }
}
