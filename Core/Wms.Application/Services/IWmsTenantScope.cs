using System;

namespace Wms.Application.Services
{
    /// <summary>
    /// Bu isteğin / işin (DI scope) hangi şirketin WMS verisiyle çalıştığı. <c>WmsDbContext</c> bağlantısını buna göre seçer:
    /// şirketin firma veritabanına bağlanır; aktif firma veritabanı olmayan şirkette <c>AppErrors.CompanyDatabaseMissing</c> alır.
    /// </summary>
    /// <remarks>
    /// Oturumlu istekte bir şey yapmak gerekmez: şirket token'daki kullanıcıdan bulunur. Açıkça <see cref="Use"/> çağrılması
    /// gereken yerler: Sistem Yöneticisi'nin başka şirket adına yaptığı istek (şirket denetimi filtreleri çağırır), arka plan
    /// işi (şirket başına ayrı scope açılır) ve giriş istemeyen uçlar. Bir scope tek veritabanıyla çalışır.
    /// </remarks>
    public interface IWmsTenantScope
    {
        /// <summary>Açıkça seçilen şirket; seçilmediyse <c>null</c>.</summary>
        Guid? CompanyId { get; }

        /// <summary>
        /// Scope'un şirketini seçer. Bağlantı başka bir veritabanına açıldıktan sonra farklı veritabanındaki şirket seçilirse
        /// <see cref="InvalidOperationException"/> fırlatır.
        /// </summary>
        void Use(Guid companyId);

        /// <summary>Şirket açıkça seçilmezse bu kullanıcının şirketi kullanılır (istek başında bir kez verilir).</summary>
        void UseUser(Guid userId);
    }
}
