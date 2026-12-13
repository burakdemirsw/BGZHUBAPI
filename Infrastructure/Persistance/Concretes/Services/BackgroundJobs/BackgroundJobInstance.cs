using System;
using System.Diagnostics;

namespace Persistance.Concretes.Services.BackgroundJobs;

/// <summary>İş kilidine yazılan örnek adı ("sunucu:süreç no") ve o örneğin hâlâ çalışıp çalışmadığı.</summary>
internal static class BackgroundJobInstance
{
    /// <summary>Bu örneğin adı.</summary>
    public static string Name { get; } = $"{Environment.MachineName}:{Environment.ProcessId}";

    /// <summary>
    /// Kilidin sahibi bu sunucudaki kapanmış bir örnek mi. Başka sunucudaki ya da durumu okunamayan örnek çalışıyor sayılır:
    /// kilidi süresi dolana kadar durur.
    /// </summary>
    public static bool IsGone(string? instanceName)
    {
        if (instanceName is null || instanceName == Name)
            return false;

        var separator = instanceName.LastIndexOf(':');
        if (separator <= 0
            || !string.Equals(instanceName[..separator], Environment.MachineName, StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(instanceName[(separator + 1)..], out var processId))
            return false;

        try
        {
            using var process = Process.GetProcessById(processId);
            using var current = Process.GetCurrentProcess();
            // Windows kapanan sürecin numarasını başka bir programa verebilir.
            return !string.Equals(process.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            // Bu numarada çalışan süreç yok.
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
