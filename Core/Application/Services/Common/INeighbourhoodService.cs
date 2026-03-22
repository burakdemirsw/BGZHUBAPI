using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Neighbourhood;

namespace Application.Services;

public interface INeighbourhoodService
{
    Task<PagedResult<NeighbourhoodResponse>> GetPagedAsync(PaginationRequest request);
    Task<NeighbourhoodResponse> GetByIdAsync(Guid id);
    Task<List<NeighbourhoodResponse>> GetByDistrictIdAsync(Guid districtId);
    Task<NeighbourhoodResponse> CreateAsync(CreateNeighbourhoodRequest request);
    Task UpdateAsync(Guid id, UpdateNeighbourhoodRequest request);
    Task DeleteAsync(Guid id);
}
