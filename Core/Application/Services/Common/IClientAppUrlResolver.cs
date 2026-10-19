namespace Application.Services
{
    /// <summary>
    /// Müşteriye/kullanıcıya gönderilecek frontend adreslerini üretir. Aynı API'yi birden çok frontend
    /// kullandığı için (ör. hub.raftakip.com, sellenticai.com) adres, isteği yapan panelin adresinden
    /// çözülür; istek dışında ya da tanınmayan bir adresten çağrıldığında <c>ClientApp</c> ayarı kullanılır.
    /// </summary>
    public interface IClientAppUrlResolver
    {
        /// <summary>Verilen frontend rotası için tam adres: <c>{frontend}/{path}</c>.</summary>
        string BuildUrl(string path);
    }
}
