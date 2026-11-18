using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Enums;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// İade talebine istinaden kargo firmasında gönderi açar ve talebi gönderiye bağlayan çapraz
    /// tabloyu (dbo.WmsReturnClaimCargos) yazar. Gönderi firmaya <see cref="ICargoSenderService"/>
    /// üzerinden gider; hangi firmanın servisinin çağrıldığı burada bilinmez.
    ///
    /// Yön: paket müşteriden şirkete gelir ve ödeme tipi "alıcı öder"dir: paketi müşteri değil
    /// şirket öder. Paketi veren taraf (shipper) siparişin müşterisidir; ad, teslimat adresi, telefon
    /// ve e-posta sağlayıcıdan (Ticimax) maskelenmemiş okunur (<see cref="IOrderTrackingService"/>),
    /// belgede tekrar edilmez. Gönderiyi teslim alacak taraf yalnızca iade ucu olmayan firmalarda
    /// şirketin müşteri numarasıyla (dbo.WmsReturnClaimCargoCompanies.CustomerNo) alıcı yazılır.
    /// Müşteri paketi şubeye takip numarası / anlaşmalı gönderi no ile teslim eder.
    /// </summary>
    public sealed class WmsReturnClaimCargoService : IWmsReturnClaimCargoService
    {
        /// <summary>Kod açıklamaları bu dilden okunur.</summary>
        private const string Lang = WmsDefaults.LangCode;

        /// <summary>dbo.WmsReturnClaimStatus: 9 İptal. İptal edilmiş talebe gönderi açılmaz.</summary>
        private const byte ClaimCancelledStatusCode = 9;

        /// <summary>İade gönderisini şirket öder: CargoOrderInfo.PaymentType 2 = alıcı öder.</summary>
        private const byte ReceiverPaysPaymentType = 2;

        /// <summary>CargoOrderInfo.PackagingType: 3 Paket.</summary>
        private const int ParcelPackagingType = 3;

        private readonly WmsDbContext _context;
        private readonly ICargoSenderService _cargoSenderService;
        private readonly ICargoReferenceNumberService _cargoReferenceNumberService;
        private readonly IOrderTrackingService _orderTrackingService;

        public WmsReturnClaimCargoService(
            WmsDbContext context,
            ICargoSenderService cargoSenderService,
            ICargoReferenceNumberService cargoReferenceNumberService,
            IOrderTrackingService orderTrackingService)
        {
            _context = context;
            _cargoSenderService = cargoSenderService;
            _cargoReferenceNumberService = cargoReferenceNumberService;
            _orderTrackingService = orderTrackingService;
        }

        /// <summary>
        /// Talep için kargo gönderisi açar, sonucu çapraz tabloya yazar ve talebin takip numarasını günceller.
        /// </summary>
        public async Task<WmsReturnClaimCargoResultResponse> CreateAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            CreateWmsReturnClaimCargoRequest request,
            string? createdIp = null,
            CancellationToken cancellationToken = default)
        {
            var claim = await GetClaimAsync(companyId, extensionId, orderNumber, claimNumber, cancellationToken);

            if (claim.StatusCode == ClaimCancelledStatusCode)
                throw WmsErrors.ReturnClaimCancelled;

            var hasOpenCargo = await _context.Set<WmsReturnClaimCargo>().AsNoTracking()
                .AnyAsync(c => c.ReturnClaimId == claim.Id && !c.IsCancelled, cancellationToken);

            if (hasOpenCargo)
                throw WmsErrors.ReturnClaimCargoAlreadyExists;

            var company = await ResolveCargoCompanyAsync(companyId, request.CargoExtensionId ?? claim.CargoExtensionId, cancellationToken);

            // Paketi veren taraf siparişin müşterisidir; adres belgede tutulmadığı için sağlayıcıdan okunur.
            var customer = await _orderTrackingService.GetOrderCustomerContactAsync(
                companyId, extensionId, claim.OrderNumber, cancellationToken);

            var pieceCount = Math.Max(1, request.PieceCount ?? 1);
            var desi = Math.Max(0, request.Desi ?? 1);
            var kg = Math.Max(0, request.Kg ?? 1);

            // Firmaya giden referans belge numarası değil, hesap genelinde sürekli artan 10 haneli
            // sayıdır; iptal edilen gönderiden sonra açılan yeni gönderi de yeni numara alır.
            var referenceNumber = await _cargoReferenceNumberService.NextAsync(cancellationToken);

            // İade gönderisi: firmanın iade ucu varsa (DHL createReturnOrder) o kullanılır, yoksa
            // normal gönderi açılır. İki durumda da paketi müşteri verir, şirket öder.
            var response = await _cargoSenderService.CreateReturnCargoAsync(
                companyId,
                company.Code,
                BuildCreateRequest(claim, referenceNumber, customer, company, pieceCount, desi, kg),
                cancellationToken);

            var now = DateTime.UtcNow;
            var cargo = new WmsReturnClaimCargo
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ReturnClaimId = claim.Id,
                ClaimNumber = claim.ClaimNumber,
                OrderNumber = claim.OrderNumber,
                CargoExtensionId = company.CargoExtensionId,
                ReferenceNumber = referenceNumber,
                // DHL iade ucunda takip numarası yerine fatura numarası ve müşteriye gönderilecek
                // etiket adresi döner; ikisi de aynı kolonlarda saklanır.
                TrackingNumber = Trim(response.OrderInvoiceId),
                TrackingUrl = Trim(response.ReturnLabelUrl),
                PaymentType = ReceiverPaysPaymentType,
                PieceCount = pieceCount,
                Desi = desi,
                Kg = kg,
                IsCancelled = false,
                CreatedIp = createdIp,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _context.Set<WmsReturnClaimCargo>().AddAsync(cargo, cancellationToken);

            // Talep hangi firmaya, hangi referans ve takip numarasıyla verildiğini kendi üzerinde de taşır.
            claim.CargoExtensionId = company.CargoExtensionId;
            claim.CargoReferenceId = cargo.ReferenceNumber;
            claim.CargoTrackingNumber = cargo.TrackingNumber;
            claim.UpdatedDate = now;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (IsOpenCargoConflict(ex))
            {
                // Eşzamanlı iki istek uygulama kontrolünü birlikte geçebilir; filtreli tekil indeks
                // ikincisini durdurur. Firmada açılmış gönderi sahipsiz kalmasın diye geri alınır.
                _context.ChangeTracker.Clear();
                await TryCancelAtProviderAsync(companyId, company.Code, claim.ClaimNumber, referenceNumber, cancellationToken);
                throw WmsErrors.ReturnClaimCargoAlreadyExists;
            }

            return new WmsReturnClaimCargoResultResponse(
                MapToResponse(cargo, company.Name, company.CustomerNo),
                []);
        }

        /// <summary>
        /// Talebin açık gönderisini firmada iptal eder ve kaydı iptal olarak işaretler.
        /// </summary>
        public async Task<WmsReturnClaimCargoResponse> CancelAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            CancellationToken cancellationToken = default)
        {
            var claim = await GetClaimAsync(companyId, extensionId, orderNumber, claimNumber, cancellationToken);

            var cargo = await _context.Set<WmsReturnClaimCargo>()
                .FirstOrDefaultAsync(c => c.ReturnClaimId == claim.Id && !c.IsCancelled, cancellationToken)
                ?? throw WmsErrors.ReturnClaimCargoNotFound;

            var company = await ResolveCargoCompanyAsync(companyId, cargo.CargoExtensionId, cancellationToken);

            await _cargoSenderService.CancelCargoAsync(companyId, company.Code, new CancelCargoRequest
            {
                ReferenceId = cargo.ReferenceNumber,
                OrderNumber = cargo.ClaimNumber,
                PaymentType = cargo.PaymentType
            }, cancellationToken);

            var now = DateTime.UtcNow;
            cargo.IsCancelled = true;
            cargo.CancelledDate = now;
            cargo.UpdatedDate = now;

            // Gönderi geçersiz: talebin üzerindeki referans ve takip numarası da düşer.
            claim.CargoReferenceId = null;
            claim.CargoTrackingNumber = null;
            claim.UpdatedDate = now;

            await _context.SaveChangesAsync(cancellationToken);

            return MapToResponse(cargo, company.Name, company.CustomerNo);
        }

        /// <summary>Siparişin iade taleplerine açılmış gönderileri en yeniden eskiye listeler.</summary>
        public async Task<List<WmsReturnClaimCargoResponse>> GetByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var normalized = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                return [];

            // Sipariş numarası sağlayıcı bazında tekil olduğundan gönderi, talebin extension'ıyla sınırlanır.
            var extensionCode = await ResolveExtensionCodeAsync(extensionId, cancellationToken);
            if (extensionCode is null)
                return [];

            var claimIds = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId
                         && c.ExtensionCode == extensionCode
                         && c.OrderNumber == normalized)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            if (claimIds.Count == 0)
                return [];

            var cargos = await _context.Set<WmsReturnClaimCargo>().AsNoTracking()
                .Where(c => claimIds.Contains(c.ReturnClaimId))
                .OrderByDescending(c => c.CreatedDate)
                .ToListAsync(cancellationToken);

            var extensionIds = cargos.Select(c => c.CargoExtensionId).Distinct().ToList();

            var extensionNames = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => extensionIds.Contains(e.Id))
                .Select(e => new { e.Id, e.Name })
                .ToListAsync(cancellationToken);

            var customerNumbers = await _context.Set<WmsReturnClaimCargoCompany>().AsNoTracking()
                .Where(a => a.CompanyId == companyId && extensionIds.Contains(a.CargoExtensionId))
                .Select(a => new { a.CargoExtensionId, a.CustomerNo })
                .ToListAsync(cancellationToken);

            return cargos.Select(cargo => MapToResponse(
                    cargo,
                    extensionNames.FirstOrDefault(e => e.Id == cargo.CargoExtensionId)?.Name ?? string.Empty,
                    customerNumbers.FirstOrDefault(a => a.CargoExtensionId == cargo.CargoExtensionId)?.CustomerNo))
                .ToList();
        }

        /// <summary>
        /// Siparişin iade taleplerine açılmış, iptal edilmemiş gönderilerinin firması ve firmaya giden
        /// referans numarası (dbo.WmsReturnClaimCargos.ReferenceNumber), en yeni gönderi önce.
        /// </summary>
        public async Task<List<WmsReturnClaimCargoReferenceResponse>> GetOpenCargoReferencesByOrderAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            CancellationToken cancellationToken = default)
        {
            var normalized = orderNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                return [];

            var extensionCode = await ResolveExtensionCodeAsync(extensionId, cancellationToken);
            if (extensionCode is null)
                return [];

            var claimIds = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId
                         && c.ExtensionCode == extensionCode
                         && c.OrderNumber == normalized)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            if (claimIds.Count == 0)
                return [];

            return await GetOpenCargoReferencesAsync(claimIds, cancellationToken);
        }

        /// <summary>
        /// Talebi şirket + talep numarasıyla bulur (talep numarası şirket içinde tekildir) ve açık
        /// gönderilerini döner.
        /// </summary>
        public async Task<List<WmsReturnClaimCargoReferenceResponse>> GetOpenCargoReferencesByClaimAsync(
            Guid companyId,
            string claimNumber,
            CancellationToken cancellationToken = default)
        {
            var normalized = claimNumber?.Trim();
            if (string.IsNullOrWhiteSpace(normalized))
                throw WmsErrors.ReturnClaimNotFound;

            var claimId = await _context.Set<WmsReturnClaim>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.ClaimNumber == normalized)
                .Select(c => (Guid?)c.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw WmsErrors.ReturnClaimNotFound;

            return await GetOpenCargoReferencesAsync([claimId], cancellationToken);
        }

        /// <summary>Taleplerin iptal edilmemiş gönderileri: firma ve firmaya giden referans, en yeni önce.</summary>
        private async Task<List<WmsReturnClaimCargoReferenceResponse>> GetOpenCargoReferencesAsync(
            List<Guid> claimIds,
            CancellationToken cancellationToken)
        {
            var cargos = await _context.Set<WmsReturnClaimCargo>().AsNoTracking()
                .Where(c => claimIds.Contains(c.ReturnClaimId) && !c.IsCancelled)
                .OrderByDescending(c => c.CreatedDate)
                .Select(c => new { c.ClaimNumber, c.CargoExtensionId, c.ReferenceNumber })
                .ToListAsync(cancellationToken);

            if (cargos.Count == 0)
                return [];

            var extensionIds = cargos.Select(c => c.CargoExtensionId).Distinct().ToList();

            var extensions = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => extensionIds.Contains(e.Id))
                .Select(e => new { e.Id, e.Code, e.Name })
                .ToListAsync(cancellationToken);

            return cargos
                .Where(cargo => !string.IsNullOrWhiteSpace(cargo.ReferenceNumber))
                .Select(cargo =>
                {
                    var extension = extensions.FirstOrDefault(e => e.Id == cargo.CargoExtensionId);
                    return new WmsReturnClaimCargoReferenceResponse(
                        cargo.ClaimNumber,
                        extension?.Code,
                        Trim(extension?.Name),
                        cargo.ReferenceNumber.Trim());
                })
                .ToList();
        }

        /// <summary>
        /// Talebi rotadaki şirket + sağlayıcı + sipariş ile birlikte bulur: başka bir siparişin
        /// talep numarasıyla işlem yapılamaz. Kayıt güncelleneceği için izlemeli okunur.
        /// </summary>
        private async Task<WmsReturnClaim> GetClaimAsync(
            Guid companyId,
            Guid extensionId,
            string orderNumber,
            string claimNumber,
            CancellationToken cancellationToken)
        {
            var normalizedOrder = orderNumber?.Trim();
            var normalizedClaim = claimNumber?.Trim();

            if (string.IsNullOrWhiteSpace(normalizedOrder) || string.IsNullOrWhiteSpace(normalizedClaim))
                throw WmsErrors.ReturnClaimNotFound;

            var extensionCode = await ResolveExtensionCodeAsync(extensionId, cancellationToken)
                ?? throw WmsErrors.ReturnClaimNotFound;

            return await _context.Set<WmsReturnClaim>()
                .FirstOrDefaultAsync(c => c.CompanyId == companyId
                                       && c.ExtensionCode == extensionCode
                                       && c.OrderNumber == normalizedOrder
                                       && c.ClaimNumber == normalizedClaim, cancellationToken)
                ?? throw WmsErrors.ReturnClaimNotFound;
        }

        private async Task<string?> ResolveExtensionCodeAsync(Guid extensionId, CancellationToken cancellationToken) =>
            await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == extensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken);

        /// <summary>
        /// Gönderinin açılacağı kargo firmasını çözer: firma şirketin iade kargo tanımında (aktif)
        /// olmalı ve kargo servisi tanımlı olmalıdır.
        /// </summary>
        private async Task<CargoCompany> ResolveCargoCompanyAsync(
            Guid companyId,
            Guid? cargoExtensionId,
            CancellationToken cancellationToken)
        {
            var query = _context.Set<WmsReturnClaimCargoCompany>().AsNoTracking()
                .Where(c => c.CompanyId == companyId && c.IsActive);

            if (cargoExtensionId.HasValue)
                query = query.Where(c => c.CargoExtensionId == cargoExtensionId.Value);

            var entity = await query
                .OrderBy(c => c.SortOrder).ThenBy(c => c.CargoExtensionId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw WmsErrors.ReturnClaimCargoCompanyNotFound;

            var extension = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == entity.CargoExtensionId)
                .Select(e => new { e.Code, e.Name })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw WmsErrors.ReturnClaimCargoCompanyNotFound;

            if (!_cargoSenderService.IsSupported(extension.Code))
                throw AppErrors.CargoProviderNotSupported(extension.Code);

            // Teslim alacak taraf (iade ucu olmayan firmalarda alıcı) müşteri numarasıyla bildirilir.
            if (string.IsNullOrWhiteSpace(entity.CustomerNo))
                throw WmsErrors.ReturnClaimCargoCustomerNoMissing;

            return new CargoCompany(entity.CargoExtensionId, extension.Code, extension.Name, entity.CustomerNo, entity.AccountTitle);
        }

        /// <summary>
        /// Firmaya giden iade gönderisi isteği: paketi veren taraf (shipper) siparişin müşterisidir
        /// (sağlayıcıdaki ad + teslimat adresi + telefon), teslim alacak taraf şirketin firmadaki
        /// hesabıdır, ödeme tipi "alıcı öder", belge numarası siparişin numarasıdır.
        /// </summary>
        private static CreateReturnCargoRequest BuildCreateRequest(
            WmsReturnClaim claim,
            string referenceNumber,
            OrderTrackingCustomerContactResponse customer,
            CargoCompany company,
            int pieceCount,
            int desi,
            int kg) =>
            new()
            {
                Order = new CargoOrderInfo
                {
                    // Firmaya giden belge numarası (DHL billOfLandingId) siparişin kendi numarasıdır;
                    // iade belgesinin numarası gönderi içeriğinde ve açıklamasında taşınır.
                    OrderNumber = claim.OrderNumber,
                    ReferenceId = referenceNumber,
                    PaymentType = ReceiverPaysPaymentType,
                    PackagingType = ParcelPackagingType,
                    Content = $"İade paketi - {claim.ClaimNumber}",
                    Description = $"İade talebi: {claim.ClaimNumber} - Sipariş: {claim.OrderNumber}"
                },
                Shipper = new CargoPartyInfo
                {
                    FullName = customer.FullName ?? string.Empty,
                    Address = customer.Address ?? string.Empty,
                    CityName = customer.City ?? string.Empty,
                    DistrictName = customer.District ?? string.Empty,
                    MobilePhoneNumber = customer.Phone ?? string.Empty,
                    Email = customer.Email
                },
                Receiver = new CargoPartyInfo
                {
                    // Taraf adı kargo firmasının değil, şirketin firmadaki hesap ünvanıdır.
                    CustomerId = company.CustomerNo,
                    FullName = company.AccountTitle ?? string.Empty
                },
                Pieces = BuildPieces(pieceCount, desi, kg)
            };

        /// <summary>
        /// İstekteki toplam desi/ağırlık paketlere bölünür; kalan ilk pakete yazılır, böylece
        /// firmaya giden toplam değişmez.
        /// </summary>
        private static List<CargoPieceInfo> BuildPieces(int pieceCount, int desi, int kg) =>
            Enumerable.Range(0, pieceCount)
                .Select(index => new CargoPieceInfo
                {
                    Desi = desi / pieceCount + (index == 0 ? desi % pieceCount : 0),
                    Kg = kg / pieceCount + (index == 0 ? kg % pieceCount : 0)
                })
                .ToList();

        /// <summary>
        /// Eşzamanlılık yarışında firmada açılmış gönderiyi geri alır. İptal de başarısız olursa
        /// kayıt dbo.CargoShipments'ta kalır; asıl hata (talepte zaten gönderi var) gizlenmez.
        /// </summary>
        private async Task TryCancelAtProviderAsync(
            Guid companyId,
            string providerCode,
            string claimNumber,
            string referenceNumber,
            CancellationToken cancellationToken)
        {
            try
            {
                await _cargoSenderService.CancelCargoAsync(companyId, providerCode, new CancelCargoRequest
                {
                    ReferenceId = referenceNumber,
                    OrderNumber = claimNumber,
                    PaymentType = ReceiverPaysPaymentType
                }, cancellationToken);
            }
            catch
            {
                // Gönderinin kendisi CargoShipments'a yazılır; hata burada yutulur.
            }
        }

        /// <summary>
        /// <c>UQ_WmsReturnClaimCargos_OpenClaim</c> (aynı talebe ikinci açık gönderi) veya
        /// <c>UQ_WmsReturnClaimCargos_Reference</c> ihlali mi? SQL Server tekil kısıt/indeks
        /// ihlalini 2601/2627 ile bildirir.
        /// </summary>
        private static bool IsOpenCargoConflict(DbUpdateException exception) =>
            exception.InnerException is SqlException { Number: 2601 or 2627 } sql
            && sql.Message.Contains("UQ_WmsReturnClaimCargos", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Müşteriye paketi hangi firmaya hangi anlaşmalı gönderi numarasıyla vereceği, gönderinin
        /// geçerli olup olmadığı ve firmaya giden referans numarası döner; gönderinin kalan alanları
        /// belgede ve dbo.CargoShipments'tadır.
        /// </summary>
        private static WmsReturnClaimCargoResponse MapToResponse(
            WmsReturnClaimCargo cargo,
            string cargoCompanyName,
            string? cargoCustomerNo) =>
            new(
                cargo.Id,
                cargo.ClaimNumber,
                cargo.OrderNumber,
                cargoCompanyName,
                cargoCustomerNo,
                !cargo.IsCancelled,
                cargo.ReferenceNumber,
                cargo.CreatedDate);

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        /// <summary>
        /// Gönderinin açılacağı kargo firması, şirketin o firmadaki anlaşmalı gönderi numarası ve
        /// hesabın ünvanı (firmaya gönderilen taraf adı).
        /// </summary>
        private sealed record CargoCompany(
            Guid CargoExtensionId,
            string Code,
            string Name,
            string? CustomerNo,
            string? AccountTitle);
    }
}
