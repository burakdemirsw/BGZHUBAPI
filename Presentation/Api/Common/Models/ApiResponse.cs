using System.Text.Json.Serialization;

namespace Api.Common.Models;

/// <summary>
/// Tüm API yanıtları için standart wrapper sınıfı.
/// </summary>
public class ApiResponse<T>
{
    public int StatusCode { get; set; }
    public T? Data { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DataCount { get; set; }

    /// <summary>Hata yanıtında kullanıcıya gösterilecek mesaj (AppException mesajı); başarılı yanıtta boş.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorCode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InnerError { get; set; }

    /// <summary>İşlem bekletiliyorsa (ör. yanlış şifre, <c>AUTH_019</c>) yeniden denemeye kalan saniye; ekran geri sayım gösterir.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RetryAfterSeconds { get; set; }

    /// <summary>
    /// Başarılı yanıt oluşturur.
    /// </summary>
    public static ApiResponse<T> Success(T data, int? dataCount = null, int statusCode = 200)
    {
        return new ApiResponse<T>
        {
            StatusCode = statusCode,
            Data = data,
            DataCount = dataCount
        };
    }

    /// <summary>
    /// Başarılı yanıt oluşturur (201 Created).
    /// </summary>
    public static ApiResponse<T> Created(T data)
    {
        return new ApiResponse<T>
        {
            StatusCode = 201,
            Data = data
        };
    }

    /// <summary>
    /// Hata yanıtı oluşturur.
    /// </summary>
    public static ApiResponse<T> Fail(string message, int statusCode = 400, string? traceId = null, string? errorCode = null, string? innerError = null)
    {
        return new ApiResponse<T>
        {
            StatusCode = statusCode,
            Data = default,
            Message = message,
            TraceId = traceId,
            ErrorCode = errorCode,
            InnerError = innerError
        };
    }

    /// <summary>
    /// Data olmadan başarılı yanıt (NoContent).
    /// </summary>
    public static ApiResponse<T> NoContent(string message)
    {
        return new ApiResponse<T>
        {
            StatusCode = 204,
            Data = default
        };
    }

    /// <summary>
    /// Bulunamadı yanıtı.
    /// </summary>
    public static ApiResponse<T> NotFound(string message)
    {
        return new ApiResponse<T>
        {
            StatusCode = 404,
            Data = default
        };
    }
}
