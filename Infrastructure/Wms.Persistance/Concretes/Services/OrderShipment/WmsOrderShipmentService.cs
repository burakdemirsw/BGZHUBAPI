using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Domain.Exceptions;
using Extension.Application.DTOs.Cargo;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Extension.Application.Services.Cargo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Wms.Application.DTOs.OrderShipment;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.ReadOnly;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.OrderShipment
{
    /// <summary>
    /// Siparişi iade talebinden bağımsız olarak kargo firmasına bildirir ve gönderiyi
    /// dbo.WmsOrderShipments'a yazar. Gönderi firmaya <see cref="ICargoSenderService"/> üzerinden gider;
    /// hangi firmanın servisinin çağrıldığı burada bilinmez.
    ///
    /// Yön: paket şirketten müşteriye gider, ödeme tipi "gönderici öder"dir. Alıcı siparişin
    /// müşterisidir; ad, teslimat adresi, telefon ve e-posta sağlayıcıdan maskelenmemiş okunur
    /// (<see cref="IOrderShipmentSourceService"/>), belgede tekrar edilmez. Gönderen taraf kargo
    /// firmasının şirkete tanımlı hesabıdır (extension kimlik bilgileri).
    ///
    /// Bir siparişe birden çok gönderi açılabilir. Kapıda ödeme siparişten otomatik uygulanır; ancak
    /// siparişin iptal edilmemiş kapıda ödemeli bir gönderisi varsa tutar ikinci kez tahsil edilmesin
    /// diye yeni gönderi kapıda ödemesiz açılır.
    /// </summary>
    public sealed class WmsOrderShipmentService : IWmsOrderShipmentService
    {
        /// <summary>CargoOrderInfo.PaymentType: 1 = gönderici öder.</summary>
        private const byte SenderPaysPaymentType = 1;

        /// <summary>CargoOrderInfo.PackagingType: 3 Paket.</summary>
        private const int ParcelPackagingType = 3;

        private const int MaxPageSize = 100;

        /// <summary>
        /// Sipariş gönderilerinin kargo numarası üreteci (3.000.000.000'lı seri). İade gönderileri
        /// dbo.CargoReferenceNumbers'ı (2.000.000.000'lı seri) kullanır; aralıklar çakışmaz.
        /// </summary>
        private const string ReferenceSequenceSql = "SELECT NEXT VALUE FOR dbo.WmsOrderShipmentReferenceNumbers;";

        private readonly WmsDbContext _context;
        private readonly ICargoSenderService _cargoSenderService;
        private readonly IOrderShipmentSourceService _orderShipmentSourceService;

        public WmsOrderShipmentService(
            WmsDbContext context,
            ICargoSenderService cargoSenderService,
            IOrderShipmentSourceService orderShipmentSourceService)
        {
            _context = context;
            _cargoSenderService = cargoSenderService;
            _orderShipmentSourceService = orderShipmentSourceService;
        }

        /// <inheritdoc />
        public async Task<PagedResult<WmsOrderShipmentResponse>> GetPagedAsync(
            PaginationRequest request,
            CancellationToken cancellationToken = default)
        {
            var pageNumber = Math.Max(1, request.PageNumber);
            var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

            var query = _context.Set<WmsOrderShipment>().AsNoTracking()
                .Where(s => s.CompanyId == request.CompanyId);

            var term = request.SearchTerm?.Trim();
            if (!string.IsNullOrEmpty(term))
            {
                query = query.Where(s => s.OrderNumber.Contains(term)
                                      || s.ReferenceNumber.Contains(term)
                                      || (s.TrackingNumber != null && s.TrackingNumber.Contains(term)));
            }

            var totalCount = await query.CountAsync(cancellationToken);

            var shipments = await query
                .OrderByDescending(s => s.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            var items = await MapAsync(shipments, cancellationToken);
            return PagedResult<WmsOrderShipmentResponse>.Create(items, pageNumber, pageSize, totalCount);
        }

        /// <inheritdoc />
        public async Task<WmsOrderShipmentResponse> CreateAsync(
            CreateWmsOrderShipmentRequest request,
            Guid userId,
            string? createdIp = null,
            CancellationToken cancellationToken = default)
        {
            var source = await _orderShipmentSourceService.GetAsync(
                request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

            if (source.IsCancelled)
                throw WmsErrors.OrderShipmentOrderCancelled;

            var recipient = source.Recipient;
            if (string.IsNullOrWhiteSpace(recipient.Address) || string.IsNullOrWhiteSpace(recipient.Phone))
                throw WmsErrors.OrderShipmentRecipientMissing;

            var extensionCode = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == request.ExtensionId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.OrderTrackingExtensionNotFound;

            var company = await ResolveCargoCompanyAsync(request.CompanyId, request.CargoExtensionId, cancellationToken);

            // Kapıda ödeme tutarı siparişin yalnızca bir gönderisinde tahsil edilir.
            var hasOpenCod = await _context.Set<WmsOrderShipment>().AsNoTracking()
                .AnyAsync(s => s.CompanyId == request.CompanyId
                            && s.ExtensionCode == extensionCode
                            && s.OrderNumber == source.OrderNumber
                            && !s.IsCancelled
                            && s.IsCashOnDelivery, cancellationToken);

            var applyCod = source.IsCashOnDelivery && !hasOpenCod;
            var codAmount = applyCod ? source.CashOnDeliveryAmount : 0m;

            var pieceCount = Math.Max(1, request.PieceCount ?? 1);
            var desi = Math.Max(0, request.Desi ?? 1);
            var kg = Math.Max(0, request.Kg ?? 1);

            // Kargo numarası: 3.000.000.000'lı seriden sürekli artan 10 haneli sayı; her gönderi yeni numara alır.
            var referenceNumber = await NextReferenceNumberAsync(cancellationToken);

            var response = await _cargoSenderService.CreateCargoAsync(
                request.CompanyId,
                company.Code,
                BuildCreateRequest(source.OrderNumber, referenceNumber, recipient, applyCod, codAmount,
                    source.IsCashPayment, pieceCount, desi, kg),
                cancellationToken);

            var now = DateTime.UtcNow;
            var shipment = new WmsOrderShipment
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                ExtensionCode = extensionCode,
                OrderNumber = source.OrderNumber,
                CargoExtensionId = company.CargoExtensionId,
                ReferenceNumber = referenceNumber,
                TrackingNumber = Trim(response.TrackingNumber),
                TrackingUrl = Trim(response.TrackingUrl),
                PaymentType = SenderPaysPaymentType,
                IsCashOnDelivery = applyCod,
                CodAmount = codAmount,
                PieceCount = pieceCount,
                Desi = desi,
                Kg = kg,
                IsCancelled = false,
                CreatedIp = createdIp,
                CreatedUserId = userId,
                LastUpdatedUserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _context.Set<WmsOrderShipment>().AddAsync(shipment, cancellationToken);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Firmada açılmış gönderi sahipsiz kalmasın diye geri alınır; asıl hata gizlenmez.
                _context.ChangeTracker.Clear();
                await TryCancelAtProviderAsync(request.CompanyId, company.Code, source.OrderNumber, referenceNumber, cancellationToken);
                throw;
            }

            return (await MapAsync([shipment], cancellationToken))[0];
        }

        /// <summary>
        /// Sıradaki kargo numarası. SEQUENCE eşzamanlı isteklerde kilit beklemeden artar ve değeri geri
        /// almaz. <c>NEXT VALUE FOR</c> alt sorguda çalışmadığı için komut ham bağlantıda çalıştırılır
        /// (<c>CargoReferenceNumberService</c> ile aynı yöntem).
        /// </summary>
        private async Task<string> NextReferenceNumberAsync(CancellationToken cancellationToken)
        {
            var connection = _context.Database.GetDbConnection();
            var isOpenedHere = connection.State != ConnectionState.Open;
            if (isOpenedHere)
                await connection.OpenAsync(cancellationToken);

            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = ReferenceSequenceSql;
                command.Transaction = _context.Database.CurrentTransaction?.GetDbTransaction();

                var result = await command.ExecuteScalarAsync(cancellationToken);
                return Convert.ToInt64(result, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            }
            finally
            {
                if (isOpenedHere)
                    await connection.CloseAsync();
            }
        }

        /// <summary>
        /// Gönderinin açılacağı kargo firmasını şirketin kargo tanımından (dbo.WmsReturnClaimCargoCompanies,
        /// aktif) çözer. Firma verilmezse sıradaki ilk aktif firma kullanılır. İade gönderisinden farklı
        /// olarak müşteri numarası aranmaz: gönderen taraf firmanın şirkete tanımlı hesabıdır.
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
                ?? throw WmsErrors.OrderShipmentCargoCompanyNotFound;

            var extension = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => e.Id == entity.CargoExtensionId)
                .Select(e => new { e.Code, e.Name })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw WmsErrors.OrderShipmentCargoCompanyNotFound;

            if (!_cargoSenderService.IsSupported(extension.Code))
                throw AppErrors.CargoProviderNotSupported(extension.Code);

            return new CargoCompany(entity.CargoExtensionId, extension.Code);
        }

        /// <summary>
        /// Firmaya giden gönderi isteği: alıcı siparişin müşterisidir (sağlayıcıdaki teslimat adresi +
        /// telefon), ödeme tipi "gönderici öder", belge numarası siparişin numarasıdır.
        /// </summary>
        private static CreateCargoRequest BuildCreateRequest(
            string orderNumber,
            string referenceNumber,
            OrderTrackingCustomerContactResponse recipient,
            bool isCashOnDelivery,
            decimal codAmount,
            bool? isCashPayment,
            int pieceCount,
            int desi,
            int kg) =>
            new()
            {
                Order = new CargoOrderInfo
                {
                    OrderNumber = orderNumber,
                    ReferenceId = referenceNumber,
                    PaymentType = SenderPaysPaymentType,
                    PackagingType = ParcelPackagingType,
                    IsCashOnDelivery = isCashOnDelivery,
                    CodAmount = codAmount,
                    IsCashPayment = isCashOnDelivery ? isCashPayment : null,
                    Content = $"Sipariş {orderNumber}",
                    Description = $"Sipariş: {orderNumber}"
                },
                Recipient = new CargoPartyInfo
                {
                    FullName = recipient.FullName ?? string.Empty,
                    Address = recipient.Address ?? string.Empty,
                    CityName = recipient.City ?? string.Empty,
                    DistrictName = recipient.District ?? string.Empty,
                    MobilePhoneNumber = recipient.Phone ?? string.Empty,
                    Email = recipient.Email
                },
                Pieces = BuildPieces(referenceNumber, pieceCount, desi, kg)
            };

        /// <summary>
        /// Toplam desi/ağırlık paketlere bölünür; kalan ilk pakete yazılır, böylece firmaya giden toplam değişmez.
        ///
        /// Koli barkodu açıkça verilir: DHL normal gönderide (createOrder) her kolide barkod ister ve boş
        /// barkodu referansla doldurmaz (iade ucu doldurur). Kural Aras'ın kendi varsayılanıyla aynıdır:
        /// tek kolide barkod kargo numarasının kendisi, çok kolide kargo numarası + "0" + sıra.
        /// </summary>
        private static List<CargoPieceInfo> BuildPieces(string referenceNumber, int pieceCount, int desi, int kg) =>
            Enumerable.Range(0, pieceCount)
                .Select(index => new CargoPieceInfo
                {
                    Barcode = pieceCount > 1 ? $"{referenceNumber}0{index}" : referenceNumber,
                    Desi = desi / pieceCount + (index == 0 ? desi % pieceCount : 0),
                    Kg = kg / pieceCount + (index == 0 ? kg % pieceCount : 0)
                })
                .ToList();

        /// <summary>Kayıt yazılamazsa firmada açılan gönderiyi geri alır; iptal de başarısız olursa yutulur.</summary>
        private async Task TryCancelAtProviderAsync(
            Guid companyId,
            string providerCode,
            string orderNumber,
            string referenceNumber,
            CancellationToken cancellationToken)
        {
            try
            {
                await _cargoSenderService.CancelCargoAsync(companyId, providerCode, new CancelCargoRequest
                {
                    ReferenceId = referenceNumber,
                    OrderNumber = orderNumber,
                    PaymentType = SenderPaysPaymentType
                }, cancellationToken);
            }
            catch
            {
                // Gönderinin kendisi dbo.CargoShipments'ta kalır.
            }
        }

        /// <summary>Sağlayıcı ve kargo firması adları tek sorguda okunur.</summary>
        private async Task<List<WmsOrderShipmentResponse>> MapAsync(
            List<WmsOrderShipment> shipments,
            CancellationToken cancellationToken)
        {
            if (shipments.Count == 0)
                return [];

            var cargoIds = shipments.Select(s => s.CargoExtensionId).Distinct().ToList();
            var sourceCodes = shipments.Select(s => s.ExtensionCode).Distinct().ToList();

            var extensions = await _context.Set<ExtensionRef>().AsNoTracking()
                .Where(e => cargoIds.Contains(e.Id) || sourceCodes.Contains(e.Code))
                .Select(e => new { e.Id, e.Code, e.Name })
                .ToListAsync(cancellationToken);

            return shipments.Select(shipment =>
                {
                    var cargo = extensions.FirstOrDefault(e => e.Id == shipment.CargoExtensionId);
                    var source = extensions.FirstOrDefault(e => e.Code == shipment.ExtensionCode);
                    return new WmsOrderShipmentResponse(
                        shipment.Id,
                        shipment.ExtensionCode,
                        Trim(source?.Name),
                        shipment.OrderNumber,
                        shipment.CargoExtensionId,
                        cargo?.Code,
                        Trim(cargo?.Name),
                        shipment.ReferenceNumber,
                        shipment.TrackingNumber,
                        shipment.TrackingUrl,
                        shipment.PaymentType,
                        shipment.IsCashOnDelivery,
                        shipment.CodAmount,
                        shipment.PieceCount,
                        shipment.Desi,
                        shipment.Kg,
                        shipment.IsCancelled,
                        shipment.CancelledDate,
                        shipment.CreatedDate);
                })
                .ToList();
        }

        private static string? Trim(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private sealed record CargoCompany(Guid CargoExtensionId, string Code);
    }
}
