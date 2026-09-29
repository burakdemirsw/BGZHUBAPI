using System.Threading;
using System.Threading.Tasks;

namespace Extension.Application.Services.Cargo
{
    /// <summary>
    /// Kargo firmalarına giden referans (entegrasyon) numarasını üretir. Firmalar bu numaranın
    /// hesap genelinde tekil olmasını ister ve bazıları belge numarası biçimini (1-RC-1) kabul etmez;
    /// bu yüzden gönderiye sürekli artan 10 haneli bir sayı verilir.
    /// </summary>
    public interface ICargoReferenceNumberService
    {
        /// <summary>
        /// Sıradaki referans numarasını üretir. Numara bir kez üretilir: çağıranın işlemi geri alınsa
        /// bile aynı numara ikinci kez dönmez.
        /// </summary>
        Task<string> NextAsync(CancellationToken cancellationToken = default);
    }
}
