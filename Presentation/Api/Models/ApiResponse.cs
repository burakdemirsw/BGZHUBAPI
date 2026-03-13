using System.Text.Json.Serialization;

namespace Api.Models;

/// <summary>
/// Tüm API yanıtları için standart wrapper sınıfı.
/// </summary>
public class ApiResponse<T>
{
    public bool IsSuccess { get; set; }
    public int StatusCode { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorCode { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? InnerError { get; set; }

    /// <summary>
    /// Başarılı yanıt oluşturur.
    /// </summary>
    public static ApiResponse<T> Success(T data, string? message = null, int statusCode = 200)
    {
        return new ApiResponse<T>
        {
            IsSuccess = true,
            StatusCode = statusCode,
            Message = message ?? "İşlem başarılı.",
            Data = data
        };
    }

    /// <summary>
    /// Başarılı yanıt oluşturur (201 Created).
    /// </summary>
    public static ApiResponse<T> Created(T data, string? message = null)
    {
        return new ApiResponse<T>
        {
            IsSuccess = true,
            StatusCode = 201,
            Message = message ?? "Kayıt başarıyla oluşturuldu.",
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
            IsSuccess = false,
            StatusCode = statusCode,
            Message = message,
            Data = default,
            TraceId = traceId,
            ErrorCode = errorCode,
            InnerError = innerError
        };
    }

    /// <summary>
    /// Data olmadan başarılı yanıt (NoContent).
    /// </summary>
    public static ApiResponse<T> NoContent(string? message = null)
    {
        return new ApiResponse<T>
        {
            IsSuccess = true,
            StatusCode = 204,
            Message = message ?? "İşlem başarılı.",
            Data = default
        };
    }

    /// <summary>
    /// Bulunamadı yanıtı.
    /// </summary>
    public static ApiResponse<T> NotFound(string? message = null)
    {
        return new ApiResponse<T>
        {
            IsSuccess = false,
            StatusCode = 404,
            Message = message ?? "Kayıt bulunamadı.",
            Data = default
        };
    }
}
