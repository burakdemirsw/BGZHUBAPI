using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Item;
using Wms.Domain.Entities.Common;

namespace Wms.Application.Services
{
    /// <summary>
    /// Tanımların adları (XxxDesc tabloları, Nebim cdXxxDesc). Kural: her tanımın adı ana tabloda değil Desc tablosunda, dillere göre
    /// (LangCode, dbo.WmsDataLanguage = Nebim cdDataLanguage) durur; zorunlu dil (TR) her tanımda doludur. Tanım servisleri adı ana
    /// kaydın isteği / yanıtıyla birlikte bu servisle okur ve yazar.
    /// </summary>
    /// <remarks>
    /// Desc tablosu adla bulunur: <typeparamref name="TDesc"/>'in LangCode dışındaki tek <c>...Code</c> alanı tanımın kodu, tek
    /// <c>...Description</c> alanı adıdır; <c>CompanyId</c> alanı varsa tanım şirketindir. <c>TKey</c> kod alanının tipidir (string
    /// ya da byte).
    /// </remarks>
    public interface IWmsDescriptionService
    {
        /// <summary>Ad yazılabilen diller (aktif olanlar), zorunlu dil (TR) başta; adları Türkçe.</summary>
        Task<List<WmsLanguageOption>> GetLanguagesAsync(CancellationToken cancellationToken = default);

        /// <summary>Tanımların bütün dillerdeki adları, koda göre (zorunlu dil başta). Adı olmayan kod sözlükte yoktur.</summary>
        Task<IReadOnlyDictionary<TKey, IReadOnlyList<WmsDescriptionItem>>> GetAsync<TDesc, TKey>(
            Guid? companyId, IEnumerable<TKey> codes, CancellationToken cancellationToken = default)
            where TDesc : WmsBaseEntity, new()
            where TKey : notnull;

        /// <summary>Ad tablosu; aramada ana tablonun sorgusu içinde kullanılır (aynı veritabanı bağlamı).</summary>
        IQueryable<TDesc> Query<TDesc>() where TDesc : WmsBaseEntity;

        /// <summary>
        /// Tanımın adlarını verilen listeyle eşitler: listede olmayan dil silinir, boş ad o dili siler. Kaydetmez; çağıranın
        /// <c>SaveChanges</c>'ıyla yazılır. <paramref name="items"/> null ise adlar değişmez; yeni tanımda boş liste verilir (zorunlu
        /// dil denetlenir). Ad tablosu ana kayda bağlı olduğundan yeni tanımın adı ana kayıt yazıldıktan sonra eklenir
        /// (<see cref="InTransactionAsync"/>).
        /// </summary>
        Task StageAsync<TDesc, TKey>(Guid? companyId, TKey code, IReadOnlyCollection<WmsDescriptionItem>? items, Guid userId,
            CancellationToken cancellationToken = default)
            where TDesc : WmsBaseEntity, new()
            where TKey : notnull;

        /// <summary>
        /// İşi tek veritabanı işleminde çalıştırır ve sonunda kaydeder (yeni tanım + adları). Bağlantı hatasında baştan denenir; iş her
        /// denemede kendi kaydını yeniden kurar.
        /// </summary>
        Task InTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
    }
}
