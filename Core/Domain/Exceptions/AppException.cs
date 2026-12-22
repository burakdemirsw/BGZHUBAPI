using System;

namespace Domain.Exceptions
{
    /// <summary>
    /// Uygulama genelinde fırlatılan merkezi hata sınıfı.
    /// ErrorCode ve StatusCode ile birlikte hata bilgisi taşır.
    /// </summary>
    public class AppException : Exception
    {
        public string ErrorCode { get; }
        public int StatusCode { get; }

        /// <summary>
        /// İşlem bir süre bekletiliyorsa kalan saniye: cevapta <c>retryAfterSeconds</c> ve <c>Retry-After</c> başlığı olarak
        /// gider, ekran geri sayım gösterir.
        /// </summary>
        public int? RetryAfterSeconds { get; init; }

        public AppException(string errorCode, string message, int statusCode)
            : base(message)
        {
            ErrorCode = errorCode;
            StatusCode = statusCode;
        }
    }
}
