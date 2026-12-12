using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// ONNX Runtime ile görsel modeli (CLIP / SigLIP ailesi) kullanarak görsel embedding üretimi.
    /// Lazy loading ile model dosyası olmadan da uygulama başlatılabilir.
    /// Görselin modele nasıl hazırlanacağı modele göre değişir (Onnx:Preprocess); vektör boyutu modelden okunur.
    /// </summary>
    public sealed class OnnxEmbeddingService : IEmbeddingService, IDisposable
    {
        private InferenceSession? _session;
        private readonly ILogger<OnnxEmbeddingService> _logger;
        private readonly HttpClient _httpClient;
        private readonly string _modelVersion;
        private readonly string _modelPath;
        // ONNX'in yerel kütüphanesi (onnxruntime.dll) SessionOptions ile yüklenir. Yapıcıda kurulmaz: kütüphane sunucuda
        // yüklenemezse bu servisi isteyen her şey (zamanlanmış işler dahil) kurulamaz. Yüklenemezse değer null'dır.
        private readonly Lazy<SessionOptions?> _sessionOptions;
        private readonly object _sessionLock = new();
        private readonly ImagePreprocess _preprocess;
        private readonly int _configuredDimension;
        private bool _disposed;

        private const int ImageSize = 224;
        private const int BytesPerPixel = 4;
        private const string DefaultPreprocess = "clip";

        /// <summary>Modelin arama uzayındaki çıktısı; dışa aktarılan modelde başka çıktılar da bulunabilir.</summary>
        private const string EmbeddingOutputName = "image_embeds";

        /// <summary>
        /// Model ailesine göre görsel hazırlığı (modelin eğitildiği biçim; yanlış seçilirse arama kalitesi düşer).
        /// clip: ortadan kare kırpılır. siglip: görselin tamamı kareye sığdırılır.
        /// </summary>
        private static readonly Dictionary<string, ImagePreprocess> Preprocesses = new(StringComparer.OrdinalIgnoreCase)
        {
            ["clip"] = new([0.48145466f, 0.4578275f, 0.40821073f], [0.26862954f, 0.26130258f, 0.27577711f], CenterCrop: true),
            ["siglip"] = new([0.5f, 0.5f, 0.5f], [0.5f, 0.5f, 0.5f], CenterCrop: false),
        };

        /// <inheritdoc />
        public int EmbeddingDimension
        {
            get
            {
                // Boyut modelin çıktısından okunur; model bildirmiyorsa ayardaki (Onnx:Dimension) kullanılır.
                var dimension = EmbeddingOutput(GetSession()).Value.Dimensions.LastOrDefault();
                if (dimension <= 0)
                    dimension = _configuredDimension;
                return dimension > 0
                    ? dimension
                    : throw new InvalidOperationException("ONNX modelinin vektör boyutu okunamadı; Onnx:Dimension ayarına yazın.");
            }
        }

        public string ModelVersion => _modelVersion;

        /// <inheritdoc />
        public bool IsAvailable => _session is not null || (File.Exists(_modelPath) && _sessionOptions.Value is not null);

        public OnnxEmbeddingService(
            IConfiguration config,
            ILogger<OnnxEmbeddingService> logger,
            IHttpClientFactory httpClientFactory,
            IHostEnvironment environment)
        {
            _logger = logger;
            _httpClient = httpClientFactory.CreateClient("ImageDownloader");
            _httpClient.Timeout = TimeSpan.FromSeconds(30);

            var configPath = config["Onnx:ModelPath"];
            _modelPath = string.IsNullOrEmpty(configPath)
                ? Path.Combine(environment.ContentRootPath, "App_Data", "models", "vision_model.onnx")
                : Path.IsPathRooted(configPath)
                    ? configPath
                    : Path.Combine(environment.ContentRootPath, configPath);

            _modelVersion = config["Onnx:ModelVersion"] ?? "clip-vit-b-32";
            _configuredDimension = config.GetValue<int?>("Onnx:Dimension") ?? 0;

            var preprocess = config["Onnx:Preprocess"];
            if (string.IsNullOrWhiteSpace(preprocess))
                preprocess = DefaultPreprocess;
            if (!Preprocesses.TryGetValue(preprocess, out _preprocess))
            {
                _logger.LogWarning("Onnx:Preprocess değeri tanınmıyor: {Preprocess}. {Default} kullanılıyor.", preprocess, DefaultPreprocess);
                _preprocess = Preprocesses[DefaultPreprocess];
            }

            var threads = config.GetValue<int?>("Onnx:Threads") ?? 0;
            var useGpu = config.GetValue<bool>("Onnx:UseGpu");
            _sessionOptions = new Lazy<SessionOptions?>(() => CreateSessionOptions(threads, useGpu));

            // Model dosyası kontrolü - lazy loading için sadece uyarı ver
            if (!File.Exists(_modelPath))
            {
                _logger.LogWarning(
                    "ONNX model dosyası bulunamadı: {ModelPath}. " +
                    "Embedding servisi kullanılamayacak. " +
                    "Lütfen CLIP modelini indirin ve bu yola yerleştirin.",
                    _modelPath);
            }
            else
            {
                _logger.LogInformation("ONNX model dosyası bulundu: {ModelPath}", _modelPath);
            }
        }

        /// <summary>
        /// ONNX ayarlarını kurar; yerel kütüphane yüklenemezse hata loglanır ve null döner (görselle arama kapalı kalır).
        /// </summary>
        private SessionOptions? CreateSessionOptions(int threads, bool useGpu)
        {
            SessionOptions options;
            try
            {
                options = new SessionOptions
                {
                    LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_WARNING,
                    GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                    InterOpNumThreads = 1,
                    // Katalog taraması sunucunun bütün işlemcisini kullanıp diğer istekleri yavaşlatmasın: varsayılan yarısıdır.
                    IntraOpNumThreads = threads > 0 ? threads : Math.Max(Environment.ProcessorCount / 2, 1)
                };
            }
            catch (Exception ex) when (ex is TypeInitializationException or DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
            {
                _logger.LogError(ex, "ONNX kütüphanesi (onnxruntime.dll) yüklenemedi; görselle arama kapalı.");
                return null;
            }

            // GPU kullanımı (opsiyonel)
            if (useGpu)
            {
                try
                {
                    options.AppendExecutionProvider_DML(0);
                    _logger.LogInformation("DirectML GPU execution provider aktif");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "GPU kullanılamıyor, CPU'ya düşülüyor");
                }
            }

            return options;
        }

        /// <summary>
        /// Lazy loading ile ONNX session'ı başlat.
        /// </summary>
        private InferenceSession GetSession()
        {
            if (_session != null)
                return _session;

            lock (_sessionLock)
            {
                if (_session != null)
                    return _session;

                if (!File.Exists(_modelPath))
                {
                    throw new InvalidOperationException($"ONNX model dosyası bulunamadı: {_modelPath}.");
                }

                var sessionOptions = _sessionOptions.Value
                    ?? throw new InvalidOperationException("ONNX kütüphanesi (onnxruntime.dll) yüklenemedi; ayrıntı hata logunda.");

                _session = new InferenceSession(_modelPath, sessionOptions);
                _logger.LogInformation("ONNX modeli yüklendi: {ModelPath}, Version: {Version}",
                    _modelPath, _modelVersion);

                return _session;
            }
        }

        /// <inheritdoc />
        public async Task<float[]> GenerateEmbeddingAsync(Stream imageStream, CancellationToken ct = default)
        {
            using var buffer = new MemoryStream();
            await imageStream.CopyToAsync(buffer, ct);
            return ProcessImage(buffer.ToArray());
        }

        /// <inheritdoc />
        public async Task<float[]> GenerateEmbeddingFromUrlAsync(string imageUrl, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(imageUrl);

            _logger.LogDebug("Görsel indiriliyor: {Url}", imageUrl);
            return ProcessImage(await _httpClient.GetByteArrayAsync(imageUrl, ct));
        }

        /// <inheritdoc />
        public async Task<Dictionary<string, float[]?>> GenerateEmbeddingsFromUrlsAsync(
            IEnumerable<string> imageUrls,
            int maxConcurrency = 10,
            CancellationToken ct = default)
        {
            var urls = imageUrls.ToList();
            var results = new Dictionary<string, float[]?>(urls.Count);

            if (urls.Count == 0)
                return results;

            _logger.LogInformation("Batch embedding başlatıldı. URL sayısı: {Count}, MaxConcurrency: {Concurrency}",
                urls.Count, maxConcurrency);

            using var semaphore = new SemaphoreSlim(maxConcurrency);
            var tasks = urls.Select(async url =>
            {
                await semaphore.WaitAsync(ct);
                try
                {
                    ct.ThrowIfCancellationRequested();
                    var embedding = await GenerateEmbeddingFromUrlAsync(url, ct);
                    return (url, embedding: (float[]?)embedding);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Embedding üretilemedi: {Url}", url);
                    return (url, embedding: (float[]?)null);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            var completedTasks = await Task.WhenAll(tasks);

            foreach (var (url, embedding) in completedTasks)
            {
                results[url] = embedding;
            }

            var successCount = results.Values.Count(v => v != null);
            _logger.LogInformation("Batch embedding tamamlandı. Başarılı: {Success}/{Total}",
                successCount, urls.Count);

            return results;
        }

        /// <inheritdoc />
        public Task<float[]> GenerateEmbeddingFromBytesAsync(byte[] imageBytes, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(imageBytes);
            ct.ThrowIfCancellationRequested();

            return Task.FromResult(ProcessImage(imageBytes));
        }

        private float[] ProcessImage(byte[] imageBytes)
        {
            // Lazy loading ile session al
            var session = GetSession();

            // 1. Preprocess: Resize + Normalize
            var tensor = PreprocessImage(imageBytes);

            // 2. ONNX inference çalıştır
            var inputName = session.InputMetadata.First().Key;
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, tensor)
            };

            using var results = session.Run(inputs);
            var outputName = EmbeddingOutput(session).Key;
            var output = results.First(r => r.Name == outputName).AsEnumerable<float>().ToArray();

            // 3. L2 Normalize (cosine similarity için gerekli)
            return L2Normalize(output);
        }

        private static KeyValuePair<string, NodeMetadata> EmbeddingOutput(InferenceSession session)
            => session.OutputMetadata.FirstOrDefault(o => o.Key == EmbeddingOutputName) is { Key: not null } named
                ? named
                : session.OutputMetadata.First();

        private DenseTensor<float> PreprocessImage(byte[] imageBytes)
        {
            // Telefon fotoğrafı yan kaydedilip yönü ayrıca yazılmış olabilir; okurken düzeltilir.
            using var source = SkiaImageReader.Decode(imageBytes)
                ?? throw new InvalidOperationException(
                    "Görsel okunamadı: dosya bozuk, biçimi desteklenmiyor (JPEG, PNG ya da WebP olmalı) ya da boyutları çok büyük.");

            // 224x224'e resize: modele göre ortadan kare kırpılır ya da görselin tamamı kareye sığdırılır.
            var region = new SKRectI(0, 0, source.Width, source.Height);
            if (_preprocess.CenterCrop)
            {
                var side = Math.Min(source.Width, source.Height);
                var left = (source.Width - side) / 2;
                var top = (source.Height - side) / 2;
                region = new SKRectI(left, top, left + side, top + side);
            }

            using var square = SkiaImageReader.Render(source, region, ImageSize, ImageSize);

            // [1, 3, 224, 224] tensor oluştur (NCHW format)
            var tensor = new DenseTensor<float>([1, 3, ImageSize, ImageSize]);
            var values = tensor.Buffer.Span;
            var pixels = square.GetPixelSpan();
            var rowBytes = square.RowBytes;
            var plane = ImageSize * ImageSize;

            for (int y = 0; y < ImageSize; y++)
            {
                for (int x = 0; x < ImageSize; x++)
                {
                    var pixel = y * rowBytes + x * BytesPerPixel;
                    var index = y * ImageSize + x;

                    // RGB kanalları: [0,255] → [0,1] → normalize with mean/std
                    values[index] = ((pixels[pixel] / 255f) - _preprocess.Mean[0]) / _preprocess.Std[0]; // R
                    values[plane + index] = ((pixels[pixel + 1] / 255f) - _preprocess.Mean[1]) / _preprocess.Std[1]; // G
                    values[2 * plane + index] = ((pixels[pixel + 2] / 255f) - _preprocess.Mean[2]) / _preprocess.Std[2]; // B
                }
            }

            return tensor;
        }

        private static float[] L2Normalize(float[] vector)
        {
            var norm = MathF.Sqrt(vector.Sum(x => x * x));

            if (norm < float.Epsilon)
            {
                return vector;
            }

            var result = new float[vector.Length];
            for (int i = 0; i < vector.Length; i++)
            {
                result[i] = vector[i] / norm;
            }

            return result;
        }

        public void Dispose()
        {
            if (_disposed) return;

            _session?.Dispose();
            _disposed = true;

            _logger.LogDebug("OnnxEmbeddingService disposed");
        }

        /// <summary>Görselin modele verilmeden önceki hazırlığı: renk ortalaması / sapması ve kırpma biçimi.</summary>
        private sealed record ImagePreprocess(float[] Mean, float[] Std, bool CenterCrop);
    }
}
