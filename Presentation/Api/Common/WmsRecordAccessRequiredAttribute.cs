using System.Security.Claims;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Wms.Application.Services;

namespace Api.Common;

/// <summary>
/// Şirkete ait WMS kaydının uçlarını token'daki kullanıcının şirketiyle sınırlar; başka şirketin kaydı 403
/// (<see cref="AppErrors.CompanyAccessDenied"/>) alır, Sistem Yöneticisi her şirkette işlem yapar. Denetlenenler:
/// istekteki <c>CompanyId</c>, <c>id</c> ile istenen kaydın şirketi ve gövdenin bağlandığı kayıtların (örn. satırın
/// başlığı) şirketi. Üretilmiş controller'lara <c>generate-api.py</c> yazar. Sınıfın <c>[Authorize]</c>'ı ile birlikte
/// kullanılır.
/// </summary>
/// <remarks>
/// İstekteki <c>CompanyId</c> denetimden geçince isteğin WMS veritabanını da belirler (<see cref="IWmsTenantScope"/>);
/// şirket yazmayan istek kullanıcının kendi şirketinin veritabanında aranır.
/// </remarks>
/// <remarks>Yalnız istekteki şirkete bakan uçta <see cref="CompanyAccessRequiredAttribute"/> yeterlidir.</remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class WmsRecordAccessRequiredAttribute : TypeFilterAttribute
{
    /// <param name="recordType">Ucun <c>id</c> parametresinin gösterdiği WMS entity tipi.</param>
    public WmsRecordAccessRequiredAttribute(Type recordType) : base(typeof(WmsRecordAccessFilter))
    {
        Arguments = [recordType];
    }

    private sealed class WmsRecordAccessFilter(
        Type recordType, ICompanyAccessService companyAccess, IWmsRecordCompanyResolver recordCompanies,
        IWmsTenantScope tenantScope) : IAsyncActionFilter
    {
        private const string CompanyIdName = "CompanyId";
        private const string RecordIdName = "id";

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (!Guid.TryParse(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
                throw AppErrors.CompanyAccessDenied;

            var cancellationToken = context.HttpContext.RequestAborted;
            var companyIds = new HashSet<Guid>();
            var references = new Dictionary<string, Guid>();
            Guid? recordId = null;

            foreach (var (name, value) in context.ActionArguments)
            {
                if (value is Guid id && name == RecordIdName)
                {
                    recordId = id;
                    continue;
                }

                foreach (var (field, fieldValue) in ReadIds(name, value))
                {
                    if (string.Equals(field, CompanyIdName, StringComparison.OrdinalIgnoreCase))
                        companyIds.Add(fieldValue);
                    else
                        references[field] = fieldValue;
                }
            }

            // Önce istekte yazan şirket denetlenir: kayıtlar o şirketin veritabanında aranacağı için veritabanı, erişim
            // doğrulanmadan seçilmez.
            foreach (var companyId in companyIds)
                await companyAccess.EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);

            if (companyIds.Count == 1)
                tenantScope.Use(companyIds.First());

            var recordCompanyIds = new HashSet<Guid>();
            if (recordId is { } requestedId)
            {
                // Kayıt yoksa servis kendi "bulunamadı" hatasını döner
                if (await recordCompanies.FindCompanyIdAsync(recordType, requestedId, cancellationToken) is not { } owner)
                {
                    await next();
                    return;
                }

                recordCompanyIds.Add(owner);
            }

            recordCompanyIds.UnionWith(await recordCompanies.FindReferencedCompanyIdsAsync(references, cancellationToken));

            // Şirketi bulunamayan istek denetimsiz kalmasın
            if (companyIds.Count == 0 && recordCompanyIds.Count == 0)
                throw AppErrors.CompanyAccessDenied;

            foreach (var companyId in recordCompanyIds.Except(companyIds))
                await companyAccess.EnsureCanAccessCompanyAsync(userId, companyId, cancellationToken);

            await next();
        }

        /// <summary>Parametrenin kendisi Id ise o, gövde modeliyse dolu Id alanları.</summary>
        private static IEnumerable<(string Name, Guid Value)> ReadIds(string name, object? value)
        {
            if (value is Guid id)
                return [(name, id)];

            if (value is null or string || value.GetType().IsValueType)
                return [];

            return value.GetType().GetProperties()
                .Where(property => property.GetIndexParameters().Length == 0)
                .Select(property => (property.Name, Value: property.GetValue(value) as Guid?))
                .Where(field => field.Value.HasValue)
                .Select(field => (field.Name, field.Value!.Value));
        }
    }
}
