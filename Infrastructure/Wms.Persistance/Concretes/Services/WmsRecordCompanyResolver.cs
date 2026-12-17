using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Entities.Common;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services
{
    /// <inheritdoc cref="IWmsRecordCompanyResolver" />
    /// <remarks>
    /// Ana veritabanında duran kayıtlar (<see cref="WmsHubEntities"/>) oradan, ötekiler isteğin firma veritabanından okunur.
    /// Firma veritabanındaki başka şirketin kaydı bu yüzden bulunamaz (uç "bulunamadı" döner).
    /// </remarks>
    public class WmsRecordCompanyResolver(WmsDbContext context, WmsHubDbContext hubContext) : IWmsRecordCompanyResolver
    {
        private const string CompanyIdProperty = "CompanyId";

        private static readonly MethodInfo ReadGuidMethod =
            typeof(WmsRecordCompanyResolver).GetMethod(nameof(ReadGuidAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

        /// <summary>
        /// <c>CompanyId</c>'si olmayan belge alt satırları → üst belgeye bağlandıkları alan. Üreteçteki
        /// (<c>generate-api.py</c>) <c>CHILD_PARENT</c> ile aynı kalır.
        /// </summary>
        private static readonly IReadOnlyDictionary<Type, string> ParentReferences = new Dictionary<Type, string>
        {
            [typeof(WmsOrderPostalAddress)] = nameof(WmsOrderPostalAddress.OrderHeaderId),
            [typeof(WmsOrderLineCurrency)] = nameof(WmsOrderLineCurrency.OrderLineId),
            [typeof(WmsInvoicePostalAddress)] = nameof(WmsInvoicePostalAddress.InvoiceHeaderId),
            [typeof(WmsInvoiceLineCurrency)] = nameof(WmsInvoiceLineCurrency.InvoiceLineId)
        };

        /// <summary>Alan adı → bağlandığı kayıt (veritabanındaki yabancı anahtarlar). Ad bütün tablolarda aynı kaydı gösterir.</summary>
        private static readonly IReadOnlyDictionary<string, Type> ReferencedRecords = new Dictionary<string, Type>
        {
            ["OrderHeaderId"] = typeof(WmsOrder),
            ["OrderLineId"] = typeof(WmsOrderLine),
            ["InvoiceHeaderId"] = typeof(WmsInvoice),
            ["InvoiceLineId"] = typeof(WmsInvoiceLine),
            ["ClaimId"] = typeof(WmsClaim),
            ["ClaimHeaderId"] = typeof(WmsReturnClaim),
            ["ReturnClaimId"] = typeof(WmsReturnClaim),
            ["InnerHeaderId"] = typeof(WmsInnerHeader),
            ["PickingId"] = typeof(WmsPicking),
            ["PickingLineId"] = typeof(WmsPickingLine),
            ["LabelId"] = typeof(WmsLabel),
            ["ShelfCountId"] = typeof(WmsShelfCount),
            ["PostalAddressId"] = typeof(WmsCurrAccPostalAddress),
            ["ShippingAddressId"] = typeof(WmsCurrAccPostalAddress),
            ["BillingAddressId"] = typeof(WmsCurrAccPostalAddress),
            ["ShippingPostalAddressId"] = typeof(WmsCurrAccPostalAddress),
            ["BillingPostalAddressId"] = typeof(WmsCurrAccPostalAddress),
            ["CommunicationId"] = typeof(WmsCurrAccCommunication),
            ["PersonalMobileId"] = typeof(WmsCurrAccCommunication),
            ["EArchiveEMailCommunicationId"] = typeof(WmsCurrAccCommunication),
            ["EArchiveMobileCommunicationId"] = typeof(WmsCurrAccCommunication)
        };

        /// <inheritdoc />
        public async Task<Guid?> FindCompanyIdAsync(Type recordType, Guid id, CancellationToken cancellationToken = default)
        {
            if (!ParentReferences.TryGetValue(recordType, out var parentProperty))
                return await ReadPropertyAsync(recordType, id, CompanyIdProperty, cancellationToken);

            var parentId = await ReadPropertyAsync(recordType, id, parentProperty, cancellationToken);
            return parentId is null
                ? null
                : await FindCompanyIdAsync(ReferencedRecords[parentProperty], parentId.Value, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyCollection<Guid>> FindReferencedCompanyIdsAsync(
            IReadOnlyDictionary<string, Guid> references, CancellationToken cancellationToken = default)
        {
            var companyIds = new HashSet<Guid>();
            foreach (var (property, id) in references)
            {
                if (ReferencedRecords.TryGetValue(property, out var recordType)
                    && await FindCompanyIdAsync(recordType, id, cancellationToken) is { } companyId)
                    companyIds.Add(companyId);
            }

            return companyIds;
        }

        private Task<Guid?> ReadPropertyAsync(Type recordType, Guid id, string property, CancellationToken cancellationToken) =>
            (Task<Guid?>)ReadGuidMethod.MakeGenericMethod(recordType).Invoke(this, [id, property, cancellationToken])!;

        private Task<Guid?> ReadGuidAsync<TRecord>(Guid id, string property, CancellationToken cancellationToken)
            where TRecord : WmsBaseEntity =>
            (WmsHubEntities.Contains(typeof(TRecord)) ? hubContext : context).Set<TRecord>().AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => (Guid?)EF.Property<Guid>(e, property))
                .FirstOrDefaultAsync(cancellationToken);
    }
}
