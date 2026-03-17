using System;
using System.Linq;
using System.Threading.Tasks;
using Api.Common.Models;
using Application.DTOs.Company;
using Application.Services;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Company
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CompaniesController : ControllerBase
    {
        private readonly ICompanyService _service;

        public CompaniesController(ICompanyService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _service.GetAllAsync();
            var result = items.Select(MapToListDto).ToList();
            return Ok(ApiResponse<List<CompanyListDto>>.Success(result));
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var item = await _service.GetByIdAsync(id);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Şirket bulunamadı", 404));

            return Ok(ApiResponse<CompanyDto>.Success(MapToDto(item)));
        }

        [HttpGet("tax/{taxNumber}")]
        public async Task<IActionResult> GetByTaxNumber(string taxNumber)
        {
            var item = await _service.GetByTaxNumberAsync(taxNumber);
            if (item == null)
                return NotFound(ApiResponse<object>.Fail("Şirket bulunamadı", 404));

            return Ok(ApiResponse<CompanyDto>.Success(MapToDto(item)));
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCompanyRequest request)
        {
            var entity = new Domain.Entities.Company
            {
                Name = request.Name,
                TaxNumber = request.TaxNumber,
                TaxOffice = request.TaxOffice,
                TradeRegisterNo = request.TradeRegisterNo,
                MersisNo = request.MersisNo,
                Phone = request.Phone,
                Email = request.Email,
                Website = request.Website,
                LogoUrl = request.LogoUrl,
                CountryId = request.CountryId,
                CityId = request.CityId,
                DistrictId = request.DistrictId,
                Address = request.Address,
                PostalCode = request.PostalCode
            };

            var created = await _service.CreateAsync(entity);
            var result = await _service.GetByIdAsync(created.Id);
            return Ok(ApiResponse<CompanyDto>.Created(MapToDto(result!)));
        }

        [HttpPost("update/{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCompanyRequest request)
        {
            var entity = await _service.GetByIdAsync(id);
            if (entity == null)
                return NotFound(ApiResponse<object>.Fail("Şirket bulunamadı", 404));

            entity.Name = request.Name;
            entity.TaxNumber = request.TaxNumber;
            entity.TaxOffice = request.TaxOffice;
            entity.TradeRegisterNo = request.TradeRegisterNo;
            entity.MersisNo = request.MersisNo;
            entity.Phone = request.Phone;
            entity.Email = request.Email;
            entity.Website = request.Website;
            entity.LogoUrl = request.LogoUrl;
            entity.CountryId = request.CountryId;
            entity.CityId = request.CityId;
            entity.DistrictId = request.DistrictId;
            entity.Address = request.Address;
            entity.PostalCode = request.PostalCode;
            entity.IsBlocked = request.IsBlocked;

            await _service.UpdateAsync(entity);
            var result = await _service.GetByIdAsync(id);
            return Ok(ApiResponse<CompanyDto>.Success(MapToDto(result!)));
        }

        [HttpPost("delete/{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _service.DeleteAsync(id);
            return Ok(ApiResponse<object>.NoContent("Şirket başarıyla silindi."));
        }

        private static CompanyDto MapToDto(Domain.Entities.Company company)
        {
            return new CompanyDto(
                company.Id,
                company.Name,
                company.TaxNumber,
                company.TaxOffice,
                company.TradeRegisterNo,
                company.MersisNo,
                company.Phone,
                company.Email,
                company.Website,
                company.LogoUrl,
                company.CountryId,
                company.Country?.Name,
                company.CityId,
                company.City?.Name,
                company.DistrictId,
                company.District?.Name,
                company.Address,
                company.PostalCode,
                company.IsBlocked
            );
        }

        private static CompanyListDto MapToListDto(Domain.Entities.Company company)
        {
            return new CompanyListDto(
                company.Id,
                company.Name,
                company.TaxNumber,
                company.Phone,
                company.Email,
                company.City?.Name,
                company.IsBlocked
            );
        }
    }
}
