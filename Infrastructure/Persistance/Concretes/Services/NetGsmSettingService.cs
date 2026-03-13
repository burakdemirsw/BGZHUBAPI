using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.NetGsmSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class NetGsmSettingService : INetGsmSettingService
    {
        private readonly INetGsmSettingRepository _netGsmSettingRepository;

        public NetGsmSettingService(INetGsmSettingRepository netGsmSettingRepository)
        {
            _netGsmSettingRepository = netGsmSettingRepository;
        }

        public async Task<List<NetGsmSettingResponse>> GetAllAsync()
        {
            var items = await _netGsmSettingRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ns => MapToResponse(ns)).ToList();
        }

        public async Task<NetGsmSettingResponse> GetByIdAsync(Guid id)
        {
            var ns = await _netGsmSettingRepository.GetByIdAsync(id);
            if (ns is null)
                throw AppErrors.NetGsmSettingNotFound;

            return MapToResponse(ns);
        }

        public async Task<List<NetGsmSettingResponse>> GetByApplicationIdAsync(Guid applicationId)
        {
            var items = await _netGsmSettingRepository
                .GetWhere(ns => ns.ApplicationId == applicationId, tracking: false)
                .ToListAsync();
            return items.Select(ns => MapToResponse(ns)).ToList();
        }

        public async Task<NetGsmSettingResponse> CreateAsync(CreateNetGsmSettingRequest request)
        {
            var ns = new NetGsmSetting
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                UserName = request.UserName,
                Password = request.Password,
                MessageHeader = request.MessageHeader,
                IsFirst = request.IsFirst,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };

            await _netGsmSettingRepository.AddAsync(ns);
            await _netGsmSettingRepository.SaveChangesAsync();

            return MapToResponse(ns);
        }

        public async Task UpdateAsync(Guid id, UpdateNetGsmSettingRequest request)
        {
            var ns = await _netGsmSettingRepository.GetByIdAsync(id);
            if (ns is null)
                throw AppErrors.NetGsmSettingNotFound;

            ns.ApplicationId = request.ApplicationId;
            ns.UserName = request.UserName;
            ns.Password = request.Password;
            ns.MessageHeader = request.MessageHeader;
            ns.IsFirst = request.IsFirst;
            ns.IsBlocked = request.IsBlocked;
            ns.UpdatedDate = DateTime.UtcNow;

            _netGsmSettingRepository.Update(ns);
            await _netGsmSettingRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var ns = await _netGsmSettingRepository.GetByIdAsync(id);
            if (ns is null)
                throw AppErrors.NetGsmSettingNotFound;

            _netGsmSettingRepository.Remove(ns);
            await _netGsmSettingRepository.SaveChangesAsync();
        }

        private static NetGsmSettingResponse MapToResponse(NetGsmSetting ns)
        {
            return new NetGsmSettingResponse(
                ns.Id, ns.ApplicationId, ns.UserName, ns.Password,
                ns.MessageHeader, ns.IsFirst, ns.IsBlocked,
                ns.CreatedDate, ns.UpdatedDate);
        }
    }
}
