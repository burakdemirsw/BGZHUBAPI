using System;
using System.Threading;
using System.Threading.Tasks;

namespace SmartAlerts.Persistance.Concretes.Services.Reading;

/// <summary>
/// Kanaldan bir sayfa okumayı, başarısız olursa artan aralarla yeniden dener. Büyük mağazanın ilk okuması yüzlerce sayfadır;
/// tek zaman aşımı ya da "çok sık istek" cevabı bütün okumayı boşa çıkarmamalıdır.
/// </summary>
internal static class SmartAlertReadRetry
{
    private static readonly TimeSpan[] Delays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    public static async Task<T> RunAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await read();
            }
            catch (Exception) when (attempt < Delays.Length && !cancellationToken.IsCancellationRequested)
            {
                // Son denemenin hatası çağırana gider.
            }

            await Task.Delay(Delays[attempt], cancellationToken);
        }
    }
}
