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

        public AppException(string errorCode, string message, int statusCode)
            : base(message)
        {
            ErrorCode = errorCode;
            StatusCode = statusCode;
        }
    }
}
