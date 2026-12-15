using System;
using Application.Services.Tenancy;
using Wms.Application.Services;

namespace Wms.Persistance.Context
{
    /// <inheritdoc cref="IWmsTenantScope" />
    public sealed class WmsTenantScope(ICompanyDatabaseDirectory directory) : IWmsTenantScope
    {
        private Guid? _userId;
        private string? _connectionString;

        public Guid? CompanyId { get; private set; }

        public void Use(Guid companyId)
        {
            if (companyId == Guid.Empty || companyId == CompanyId)
                return;

            // Bağlantı açıldıysa scope'un veritabanı bellidir: aynı veritabanındaki başka şirket sorun değildir (ana veritabanı
            // bütün firma veritabanı olmayan şirketleri taşır), başka veritabanı ise aynı scope'ta okunamaz.
            if (_connectionString is not null && directory.GetConnectionString(companyId) != _connectionString)
                throw new InvalidOperationException(
                    "WMS bağlantısı başka bir firmanın veritabanına açıldıktan sonra şirket değiştirilemez; şirket başına ayrı scope açılmalı.");

            CompanyId = companyId;
        }

        public void UseUser(Guid userId)
        {
            if (userId != Guid.Empty)
                _userId ??= userId;
        }

        /// <summary>Scope'un bağlantısı; ilk soruda belirlenir ve scope boyunca değişmez.</summary>
        internal string ResolveConnectionString() =>
            _connectionString ??= directory.GetConnectionString(
                CompanyId ?? (_userId is { } userId ? directory.FindUserCompanyId(userId) : null));

        /// <summary>Aynı şirket seçimini başka bir scope'a taşır (ör. günlüğün ayrı scope'u).</summary>
        internal void CopyTo(WmsTenantScope other)
        {
            other._userId = _userId;
            other.CompanyId = CompanyId;
        }
    }
}
