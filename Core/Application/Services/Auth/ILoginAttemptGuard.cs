using System;

namespace Application.Services
{
    /// <summary>
    /// Hesap (e-posta) başına yanlış şifre sayacı: art arda yanlış girilince giriş kademeli olarak bekletilir. IP sınırından
    /// ayrıdır; istekler farklı adreslerden gelse de hesap başına şifre denemesini keser. Kayıtlı olmayan adres de aynı
    /// sayılır: hangi adresin kayıtlı olduğu cevaptan anlaşılmaz.
    /// </summary>
    public interface ILoginAttemptGuard
    {
        /// <summary>Adreste bekleme sürüyorsa kalan süre, sürmüyorsa <see cref="TimeSpan.Zero"/>.</summary>
        TimeSpan GetRemainingWait(string email);

        /// <summary>Yanlış şifreyi sayar; başlayan beklemeyi ya da bekleme başlamadan önce kalan deneme hakkını döner.</summary>
        LoginFailure RegisterFailure(string email);

        /// <summary>Sayacı sıfırlar: doğru şifreyle girişte ve şifre değişince.</summary>
        void Reset(string email);
    }

    /// <param name="AttemptsLeft">Bekleme başlamadan önce kalan yanlış deneme hakkı; bekleme başladıysa 0.</param>
    /// <param name="Wait">Bu yanlış denemeyle başlayan bekleme; başlamadıysa <see cref="TimeSpan.Zero"/>.</param>
    /// <param name="IsFirstWait">
    /// Sayaç sıfırlandıktan sonraki ilk bekleme: hesap sahibine mail bununla gider (uzayan beklemelerde yeniden gitmez).
    /// </param>
    public sealed record LoginFailure(int AttemptsLeft, TimeSpan Wait, bool IsFirstWait);
}
