using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wms.Persistance.Concretes.Services.OrderImport.Adapters
{
    /// <summary>
    /// Sağlayıcı modelinin WmsOrders.RawPayload'a yazılacak ham JSON'u. Tüm adaptörler aynı ayarı kullanır ki
    /// aynı sipariş tekrar geldiğinde gelen kutusu hash'i (PayloadHash) eşleşsin.
    /// </summary>
    internal static class WmsOrderSourceJson
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

        public static T? Deserialize<T>(string? json)
            => string.IsNullOrWhiteSpace(json) ? default : JsonSerializer.Deserialize<T>(json, Options);
    }
}
