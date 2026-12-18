using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;

namespace Extension.Application.Services.Nebim;

/// <summary>
/// Nebim query tanımlarının yönetimi için servis arayüzü.
/// </summary>
public interface INebimQueryCatalogService
{
    Task<List<NebimQueryResponse>> GetByCompanyIdAsync(Guid companyId);
    Task<NebimQueryResponse> CreateAsync(CreateNebimQueryRequest request);
    Task UpdateAsync(Guid id, UpdateNebimQueryRequest request);
    Task DeleteAsync(Guid id);

    Task<NebimQueryParameterResponse> CreateParameterAsync(CreateNebimQueryParameterRequest request);
    Task UpdateParameterAsync(Guid id, UpdateNebimQueryParameterRequest request);
    Task DeleteParameterAsync(Guid id);
}
