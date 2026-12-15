using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Application.Services.Tenancy;
using Domain.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Tenancy
{
    /// <inheritdoc cref="ICompanyDatabaseDirectory" />
    /// <remarks>
    /// Tekil (singleton) ve EF'siz: bağlantı açılırken, bağlamın dışında sorulur. Rehber okunamazsa eldeki son kopya
    /// kullanılmaya devam eder; hiç okunamadıysa hata fırlatılır.
    /// </remarks>
    public sealed class CompanyDatabaseDirectory : ICompanyDatabaseDirectory
    {
        private const byte StatusActive = 1;
        private const byte StatusSuspended = 2;

        /// <summary>Firma veritabanı başına bağlantı havuzu üst sınırı: tek firma sunucunun bağlantılarını tüketmesin.</summary>
        private const int TenantMaxPoolSize = 40;

        private static readonly TimeSpan DirectoryLifetime = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan UserLifetime = TimeSpan.FromMinutes(5);

        private readonly ILogger<CompanyDatabaseDirectory> _logger;
        private readonly object _gate = new();
        private readonly ConcurrentDictionary<Guid, (Guid? CompanyId, DateTime ReadAt)> _userCompanies = new();

        private Dictionary<Guid, Entry>? _entries;
        private DateTime _entriesReadAt;

        public CompanyDatabaseDirectory(string mainConnectionString, ILogger<CompanyDatabaseDirectory> logger)
        {
            MainConnectionString = mainConnectionString;
            _logger = logger;
        }

        public string MainConnectionString { get; }

        public string GetConnectionString(Guid? companyId)
        {
            if (companyId is not { } id || !GetEntries().TryGetValue(id, out var entry))
                throw AppErrors.CompanyDatabaseMissing;

            return entry.Status switch
            {
                StatusActive => entry.ConnectionString,
                StatusSuspended => throw AppErrors.CompanyDatabaseSuspended,
                _ => throw AppErrors.CompanyDatabaseMissing
            };
        }

        public bool HasDatabase(Guid companyId) =>
            GetEntries().TryGetValue(companyId, out var entry) && entry.Status == StatusActive;

        public Guid? FindUserCompanyId(Guid userId)
        {
            if (userId == Guid.Empty)
                return null;

            if (_userCompanies.TryGetValue(userId, out var cached) && DateTime.UtcNow - cached.ReadAt < UserLifetime)
                return cached.CompanyId;

            using var connection = new SqlConnection(MainConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT CompanyId FROM dbo.Users WHERE Id = @id";
            command.Parameters.AddWithValue("@id", userId);
            var companyId = command.ExecuteScalar() as Guid?;

            _userCompanies[userId] = (companyId, DateTime.UtcNow);
            return companyId;
        }

        public void Invalidate()
        {
            lock (_gate)
                _entriesReadAt = DateTime.MinValue;
            _userCompanies.Clear();
        }

        private Dictionary<Guid, Entry> GetEntries()
        {
            var entries = _entries;
            if (entries is not null && DateTime.UtcNow - _entriesReadAt < DirectoryLifetime)
                return entries;

            lock (_gate)
            {
                if (_entries is not null && DateTime.UtcNow - _entriesReadAt < DirectoryLifetime)
                    return _entries;

                try
                {
                    _entries = ReadEntries();
                    _entriesReadAt = DateTime.UtcNow;
                }
                catch (Exception ex) when (_entries is not null)
                {
                    // Rehber okunamadı: eldeki kopyayla devam, kısa süre sonra yeniden denenir.
                    _logger.LogWarning(ex, "Firma veritabanı rehberi okunamadı; eldeki kopya kullanılıyor.");
                    _entriesReadAt = DateTime.UtcNow - DirectoryLifetime + TimeSpan.FromSeconds(10);
                }

                return _entries!;
            }
        }

        private Dictionary<Guid, Entry> ReadEntries()
        {
            var entries = new Dictionary<Guid, Entry>();

            using var connection = new SqlConnection(MainConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            // Tablo yoksa (script henüz çalışmadı) rehber boştur: hiçbir şirketin firma veritabanı yoktur.
            command.CommandText = @"
IF OBJECT_ID(N'dbo.CompanyDatabases', N'U') IS NOT NULL
    SELECT CompanyId, ServerName, DatabaseName, Status FROM dbo.CompanyDatabases;";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var serverName = reader.IsDBNull(1) ? null : reader.GetString(1);
                var builder = new SqlConnectionStringBuilder(MainConnectionString)
                {
                    InitialCatalog = reader.GetString(2),
                    MaxPoolSize = TenantMaxPoolSize
                };
                if (!string.IsNullOrWhiteSpace(serverName))
                    builder.DataSource = serverName;

                entries[reader.GetGuid(0)] = new Entry(reader.GetByte(3), builder.ConnectionString);
            }

            return entries;
        }

        private sealed record Entry(byte Status, string ConnectionString);
    }
}
