namespace Application.DTOs.Logging;

/// <summary>dbo.AppLogs.Level değerleri.</summary>
public static class AppLogLevels
{
    public const string Request = "Request";
    public const string Error = "Error";
    public const string Warning = "Warning";
    public const string Information = "Information";
}

/// <summary>appsettings.json → RequestAudit. Hangi HTTP isteklerinin AppLogs'a yazılacağı.</summary>
public sealed class RequestAuditOptions
{
    public const string SectionName = "RequestAudit";

    /// <summary>Başarılı istek bu süreden (ms) uzun sürdüyse yazılır; 0 ise yavaş istekler yazılmaz.</summary>
    public int SlowRequestMs { get; set; } = 3000;
}

/// <summary>
/// appsettings.json → AppLogCleanup. Enabled / PollSeconds / LockMinutes yalnız ilk kurulum değeridir: iş
/// dbo.BackgroundJobs'ta (APP_LOG_CLEANUP) ilk kez açılırken yazılır, sonrasında kaynak SQL'dir.
/// </summary>
public sealed class AppLogCleanupOptions
{
    public const string SectionName = "AppLogCleanup";

    /// <summary>İş açık mı (ilk değer; sonrası BackgroundJobs.IsEnabled).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Çalışma aralığı, saniye (ilk değer; sonrası BackgroundJobs.IntervalSeconds). Varsayılan günde bir.</summary>
    public int PollSeconds { get; set; } = 86400;

    /// <summary>İşin kilidi bu süre sonunda düşer.</summary>
    public int LockMinutes { get; set; } = 30;

    /// <summary>İstek kayıtlarının (Level = Request) saklandığı gün.</summary>
    public int RequestRetentionDays { get; set; } = 7;

    /// <summary>Hata, uyarı ve bilgi kayıtlarının saklandığı gün.</summary>
    public int ErrorRetentionDays { get; set; } = 60;

    /// <summary>Bir çalışmada silinen en fazla satır; kalanı sonraki çalışmada silinir.</summary>
    public int MaxRowsPerRun { get; set; } = 200000;
}
