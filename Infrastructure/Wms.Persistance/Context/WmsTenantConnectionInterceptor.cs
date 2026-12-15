using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Wms.Persistance.Context
{
    /// <summary>
    /// <see cref="WmsDbContext"/> bağlantısını açılmadan hemen önce scope'un şirketinin veritabanına çevirir
    /// (<see cref="WmsTenantScope"/>). Şirket bağlam kurulurken değil ilk sorguda sorulur: controller ve servisler kurulurken
    /// istek gövdesindeki şirket henüz okunmamıştır.
    /// </summary>
    public sealed class WmsTenantConnectionInterceptor(WmsTenantScope tenantScope) : DbConnectionInterceptor
    {
        private bool _applied;

        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            Apply(connection);
            return result;
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Apply(connection);
            return ValueTask.FromResult(result);
        }

        private void Apply(DbConnection connection)
        {
            // Scope'un veritabanı değişmez; bağlantı nesnesi de scope'a aittir, bir kez yazmak yeter.
            if (_applied)
                return;

            connection.ConnectionString = tenantScope.ResolveConnectionString();
            _applied = true;
        }
    }
}
