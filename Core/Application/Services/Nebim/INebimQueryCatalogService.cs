using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Nebim;

namespace Application.Services.Nebim;

/// <summary>
/// Nebim query tanımlarının yönetimi için servis arayüzü.
/// </summary>
public interface INebimQueryCatalogService
{
    Task<PagedResult<NebimQueryResponse>> GetPagedAsync(PaginationRequest request);
    Task<NebimQueryResponse> GetByIdAsync(Guid id);
    Task<List<NebimQueryResponse>> GetByCompanyIdAsync(Guid companyId);
    Task<NebimQueryResponse> CreateAsync(CreateNebimQueryRequest request);
    Task UpdateAsync(Guid id, UpdateNebimQueryRequest request);
    Task DeleteAsync(Guid id);

    Task<List<NebimQueryParameterResponse>> GetParametersByQueryIdAsync(Guid nebimQueryId);
    Task<NebimQueryParameterResponse> CreateParameterAsync(CreateNebimQueryParameterRequest request);
    Task UpdateParameterAsync(Guid id, UpdateNebimQueryParameterRequest request);
    Task DeleteParameterAsync(Guid id);
}
