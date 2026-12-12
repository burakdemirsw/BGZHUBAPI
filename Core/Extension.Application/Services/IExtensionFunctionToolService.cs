using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Extension.Application.DTOs.Company;

namespace Extension.Application.Services
{
    /// <summary>
    /// Extension'lara bağlı function tool tanımlarının yönetimi için servis arayüzü.
    /// </summary>
    public interface IExtensionFunctionToolService
    {
        Task<PagedResult<ExtensionFunctionToolResponse>> GetPagedAsync(PaginationRequest request);
        Task<List<ExtensionFunctionToolResponse>> GetAllAsync();
        Task<List<ExtensionFunctionToolResponse>> GetByExtensionIdAsync(Guid extensionId);
        Task<List<ExtensionFunctionToolResponse>> GetByCompanyIdAsync(Guid companyId);
        Task<ExtensionFunctionToolResponse> GetByIdAsync(Guid id);
        Task<ExtensionFunctionToolResponse> CreateAsync(CreateExtensionFunctionToolRequest request);
        Task UpdateAsync(Guid id, UpdateExtensionFunctionToolRequest request);
        Task DeleteAsync(Guid id);

        /// <summary>
        /// Kod içinde tanımlı (MarketplaceToolRouter) function tool'ları ExtensionDefinitions ile eşleştirip
        /// ExtensionFunctionTools tablosuna global (CompanyId = null) kayıt olarak ekler; mevcut kayıtların açıklama ve parametre şemasını günceller.
        /// extensionId verilirse yalnızca o extension senkronize edilir. API açılışında kendiliğinden çalışır
        /// (ExtensionFunctionToolSyncHostedService). Tip (okuma / yazma) açıklamadan okunur; yeni yazma aracı kapalı başlar.
        /// </summary>
        Task<ExtensionFunctionToolSyncResponse> SyncFromCodeAsync(Guid? extensionId = null);
    }
}
