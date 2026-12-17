using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;
using Microsoft.Data.SqlClient;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>
/// SQL Server yolu: Integrator'ı olmayan müşterinin Nebim veritabanına doğrudan bağlanır. Yalnız API'nin kurduğu <c>ai_</c>
/// prosedürlerini çalıştırır; serbest SQL göndermez, Nebim'in kendi prosedürlerini çağırmaz ve Nebim'e kayıt yazmaz.
/// Parametreler Integrator'daki gibi metin gider, boş değer '' olur.
/// </summary>
public sealed partial class NebimSqlChannel : INebimConnectionChannel
{
    private const int CommandTimeoutSeconds = 300;
    private const int CheckTimeoutSeconds = 30;
    private const int MaxSizedParameterLength = 4000;

    // SET DATEFORMAT: kullanıcının dili Türkçe ise '2026-12-01' metni datetime'a 12 Ocak olarak çevrilir
    private const string SessionSql = "SET DATEFORMAT ymd;";

    private const string AccessCheckSql = """
        SELECT CASE WHEN HAS_PERMS_BY_NAME(N'dbo.cdItem', N'OBJECT', N'SELECT') = 1
                         OR EXISTS (SELECT 1 FROM sys.procedures WHERE schema_id = SCHEMA_ID(N'dbo') AND name LIKE N'ai[_]%')
                    THEN 1 ELSE 0 END;
        """;

    private const int MissingProcedureError = 2812;
    private const int TimeoutError = -2;

    /// <summary>SQL Server bu önem derecesinden başlayarak bağlantıyı kapatır.</summary>
    private const int ConnectionErrorClass = 20;

    // CREATE PROCEDURE / şema / nesne yetkisi yok
    private static readonly int[] PermissionErrors = [229, 262, 2760, 3701, 15151];

    /// <inheritdoc />
    public string Method => NebimConnectionMethods.Sql;

    /// <summary>Bağlanır ve veritabanının Nebim'e ait, okunabilir olduğunu doğrular. SQL yolunda oturum kimliği yoktur.</summary>
    public async Task<string> OpenSessionAsync(Guid companyId, MarketplaceCredentials credentials, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(credentials, cancellationToken);
        await using var command = new SqlCommand(AccessCheckSql, connection) { CommandTimeout = CheckTimeoutSeconds };

        if (await command.ExecuteScalarAsync(cancellationToken) is not 1)
            throw AppErrors.NebimSqlConnectionFailed(
                "Veritabanına bağlanıldı ama Nebim tabloları okunamıyor. Veri tabanı adını ve SQL kullanıcısının okuma yetkisini kontrol edin.");

        return string.Empty;
    }

    /// <inheritdoc />
    public async Task<string> RunProcAsync(Guid companyId, MarketplaceCredentials credentials, NebimRunProcRequest request, string? sessionId, CancellationToken cancellationToken)
    {
        var name = ProcedureName().Match(request.ProcName.Trim()).Groups["name"];
        if (!name.Success)
            throw AppErrors.NebimSqlProcNotAllowed;

        await using var connection = await OpenAsync(credentials, cancellationToken);
        await using var command = new SqlCommand($"[dbo].[{name.Value}]", connection)
        {
            CommandType = System.Data.CommandType.StoredProcedure,
            CommandTimeout = CommandTimeoutSeconds
        };

        foreach (var parameter in request.Parameters ?? [])
        {
            var value = parameter.Value ?? string.Empty;
            command.Parameters.Add(new SqlParameter(
                "@" + parameter.Name.TrimStart('@'),
                System.Data.SqlDbType.NVarChar,
                value.Length > MaxSizedParameterLength ? -1 : MaxSizedParameterLength) { Value = value });
        }

        try
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            return await NebimSqlRowReader.ReadAsync(reader, cancellationToken);
        }
        catch (SqlException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw ToAppException(ex, name.Value);
        }
    }

    /// <inheritdoc />
    public Task<string> PostAsync(Guid companyId, MarketplaceCredentials credentials, string content, string operationName, CancellationToken cancellationToken)
        => throw AppErrors.NebimPostRequiresIntegrator;

    /// <inheritdoc />
    public async Task<NebimInstallerCreation> TryCreateInstallerAsync(Guid companyId, MarketplaceCredentials credentials, string installerScript, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(credentials, cancellationToken);
        try
        {
            foreach (var batch in BatchSeparator().Split(installerScript).Where(batch => !string.IsNullOrWhiteSpace(batch)))
            {
                await using var command = new SqlCommand(batch, connection) { CommandTimeout = CheckTimeoutSeconds };
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return NebimInstallerCreation.Created;
        }
        catch (SqlException ex) when (PermissionErrors.Contains(ex.Number))
        {
            return NebimInstallerCreation.PermissionDenied;
        }
        catch (SqlException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw ToAppException(ex, NebimProcedurePackage.InstallerName);
        }
    }

    private static async Task<SqlConnection> OpenAsync(MarketplaceCredentials credentials, CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(NebimSqlConnectionSettings.BuildConnectionString(credentials));
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new SqlCommand(SessionSql, connection) { CommandTimeout = CheckTimeoutSeconds };
            await command.ExecuteNonQueryAsync(cancellationToken);
            return connection;
        }
        catch (Exception ex)
        {
            await connection.DisposeAsync();
            if (ex is SqlException sqlException && !cancellationToken.IsCancellationRequested)
                throw AppErrors.NebimSqlConnectionFailed(DescribeConnectionError(sqlException));
            throw;
        }
    }

    private static string DescribeConnectionError(SqlException ex) => ex.Number switch
    {
        18456 or 18452 => "SQL kullanıcı adı ya da şifresi kabul edilmedi.",
        18486 or 18487 or 18488 => "SQL kullanıcısının şifresi kilitli ya da süresi dolmuş.",
        4060 => "Veri tabanı açılamadı. Adını ve SQL kullanıcısının bu veri tabanına yetkisini kontrol edin.",
        _ => "SQL sunucusuna ulaşılamadı. Adresi, portu ve sunucunun BGZHUB'dan gelen bağlantıya açık olduğunu kontrol edin."
    };

    /// <summary>Hata metni Integrator'ınkiyle aynı biçimdedir: eksik prosedür ve açıklama tek yerden (NebimErrorReader) okunur.</summary>
    private static AppException ToAppException(SqlException ex, string procedureName)
    {
        if (ex.Number == TimeoutError)
            return AppErrors.NebimSqlError("Nebim sorgusu 5 dakikada tamamlanmadı. Daha dar bir tarih aralığıyla yeniden deneyin.");
        // Sorgu sırasında kopan bağlantı
        if (ex.Class >= ConnectionErrorClass)
            return AppErrors.NebimSqlConnectionFailed(DescribeConnectionError(ex));

        var source = ex.Number == MissingProcedureError || string.IsNullOrEmpty(ex.Procedure) ? procedureName : ex.Procedure;
        return AppErrors.NebimSqlError(NebimErrorReader.Format(ex.Number, source, ex.Message));
    }

    [GeneratedRegex(@"^(?:\[?dbo\]?\.)?\[?(?<name>ai_[A-Za-z0-9_]{1,120})\]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProcedureName();

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex BatchSeparator();
}
