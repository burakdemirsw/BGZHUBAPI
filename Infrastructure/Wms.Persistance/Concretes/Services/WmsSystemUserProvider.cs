using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.Services;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services
{
    /// <summary>
    /// <see cref="IWmsSystemUserProvider"/> implementasyonu. Sistem kullanıcısı scope ömrünce
    /// bir kez okunur; senkronda yüzlerce kayıt art arda yazıldığı için her satırda sorgu atılmaz.
    /// </summary>
    public sealed class WmsSystemUserProvider : IWmsSystemUserProvider
    {
        private readonly WmsDbContext _context;
        private Guid? _systemUserId;

        public WmsSystemUserProvider(WmsDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<Guid> ResolveAsync(Guid? userId, CancellationToken cancellationToken = default)
        {
            if (userId.HasValue && userId.Value != Guid.Empty)
                return userId.Value;

            _systemUserId ??= await _context.Users.AsNoTracking()
                .OrderBy(u => u.CreatedDate).ThenBy(u => u.Id)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync(cancellationToken);

            return _systemUserId ?? throw WmsErrors.UserContextMissing;
        }
    }
}
