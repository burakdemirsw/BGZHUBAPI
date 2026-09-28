using System.Linq;

namespace Extension.Persistance.Concretes.Services.Sms
{
    /// <summary>
    /// SMS sağlayıcılarının beklediği numara biçimi. Sağlayıcı sayısı arttıkça aynı normalizasyon
    /// tekrar yazılmasın diye tek yerde tutulur.
    /// </summary>
    internal static class SmsPhoneNumber
    {
        /// <summary>
        /// Numarayı ülke kodsuz 10 haneye indirger: "+90 532 123 45 67" → "5321234567".
        /// Biçim tutmuyorsa null döner.
        /// </summary>
        public static string? Normalize(string? phoneNumber)
        {
            var digits = new string((phoneNumber ?? string.Empty).Where(char.IsDigit).ToArray());

            if (digits.Length > 10 && digits.StartsWith("90"))
                digits = digits[2..];

            if (digits.Length == 11 && digits.StartsWith('0'))
                digits = digits[1..];

            return digits.Length == 10 ? digits : null;
        }
    }
}
