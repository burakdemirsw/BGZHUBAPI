using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Ai.Application.Services;

/// <summary>
/// Verilen görsellerden yola çıkarak yeni görsel üretir (örn. ürünün bir vücutta nasıl duracağı). Sağlayıcı OpenAI'dir; anahtar
/// diğer AI isteklerindeki gibi sağlayıcı ayarlarından (firmanın kendi anahtarı varsa ondan) okunur ve her istek AI istek
/// loglarına maliyetiyle yazılır (kredi oradan düşer). Görselin kendisi loga yazılmaz.
/// </summary>
public interface IImageGenerationService
{
    /// <summary>Görsel üretme kullanılabilir mi (aktif OpenAI sağlayıcısı ve anahtarı var mı).</summary>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

    /// <summary>Üretilen görsel; sağlayıcı hata verir ya da isteği reddederse null (hata fırlatmaz).</summary>
    Task<GeneratedImage?> EditAsync(ImageGenerationRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Sağlayıcıya gönderilen görsel (JPEG / PNG / WebP).</summary>
public sealed record ImageGenerationInput(byte[] Data, string FileName, string ContentType);

/// <summary>Prompt: üretilecek görselin tarifi. Images: kaynak görseller (en az bir). LogContext isteği başlatan uygulamayı ve kaydı taşır.</summary>
public sealed record ImageGenerationRequest(string Prompt, IReadOnlyList<ImageGenerationInput> Images, AiRequestLogContext LogContext);

/// <summary>Üretilen görselin dosyası; Extension noktayla başlar (".jpeg").</summary>
public sealed record GeneratedImage(byte[] Data, string ContentType, string Extension);

/// <summary>appsettings → "ImageGeneration" (verilmeyen değer varsayılanda kalır).</summary>
public sealed class ImageGenerationOptions
{
    public const string SectionName = "ImageGeneration";

    public string Model { get; set; } = "gpt-image-1";
    /// <summary>Boy resmi dik durur: 1024x1536.</summary>
    public string Size { get; set; } = "1024x1536";
    /// <summary>low / medium / high: kalite arttıkça süre ve maliyet artar.</summary>
    public string Quality { get; set; } = "medium";
    /// <summary>
    /// Kaynak görselin ayrıntısı (desen, düğme, dikiş) ne kadar korunsun: high / low. Boşsa gönderilmez (bu ayarı tanımayan
    /// model için).
    /// </summary>
    public string InputFidelity { get; set; } = "high";
    public string OutputFormat { get; set; } = "jpeg";
    /// <summary>JPEG / WebP sıkıştırması (0-100).</summary>
    public int OutputCompression { get; set; } = 85;
    public int TimeoutSeconds { get; set; } = 180;

    // Fiyatlar milyon token başına USD; model sohbet modelleri listesinde olmadığı için maliyet buradan hesaplanır.
    public decimal TextInputUsdPerMillion { get; set; } = 5m;
    public decimal ImageInputUsdPerMillion { get; set; } = 10m;
    public decimal OutputUsdPerMillion { get; set; } = 40m;
}
