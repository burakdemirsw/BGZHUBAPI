using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;

namespace Application.Services.BackgroundJobs;

/// <summary>
/// Zamanlayıcının çalıştırdığı iş. Her uygulama kendi işini kendi katmanında uygular ve DI'a
/// <c>IScheduledJob</c> olarak kaydeder; zamanlama, kilit ve durum takibi ortak zamanlayıcıdadır.
/// </summary>
public interface IScheduledJob
{
    /// <summary>İşin kodu ve ilk kayıt değerleri.</summary>
    BackgroundJobDefinition Definition { get; }

    /// <summary>İşi bir kez çalıştırır; işlenen kayıt sayısını döner (bilinmiyorsa null).</summary>
    Task<int?> ExecuteAsync(BackgroundJobLease lease, CancellationToken cancellationToken);
}
