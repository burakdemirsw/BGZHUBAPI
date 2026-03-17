using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// ONNX Runtime ile CLIP modeli kullanarak görsel embedding üretimi.
    /// Lazy loading ile model dosyası olmadan da uygulama başlatılabilir.
    /// </summary>
    public sealed class OnnxEmbeddingService : IEmbeddingService, IDisposable
    {
        private InferenceSession? _session;
        private readonly ILogger<OnnxEmbeddingService> _logger;
        private readonly HttpClient _httpClient;
        private readonly string _modelVersion;
        private readonly string _modelPath;
        private readonly SessionOptions _sessionOptions;
        private readonly object _sessionLock = new();
        private bool _disposed;
        private bool _modelNotFound;

        // CLIP ViT-B/32 için sabitler
        private const int ImageSize = 224;
        private const int EmbeddingDim = 512;

        // CLIP normalization değerleri
        private static readonly float[] Mean = [0.48145466f, 0.4578275f, 0.40821073f];
        private static readonly float[] Std = [0.26862954f, 0.26130258f, 0.27577711f];

        public int EmbeddingDimension => EmbeddingDim;
        public string ModelVersion => _modelVersion;

        public OnnxEmbeddingService(
            IConfiguration config,
            ILogger<OnnxEmbeddingService> logger,
            IHttpClientFactory httpClientFactory)
        {
            _logger = logger;
            _httpClient = httpClientFactory.CreateClient("ImageDownloader");
            _httpClient.Timeout = TimeSpan.FromSeconds(30);

            var configPath = config["Onnx:ModelPath"];
                        _modelPath = string.IsNullOrEmpty(configPath)
                            ? Path.Combine(AppContext.BaseDirectory, "models", "clip_visual.onnx")
                            : Path.IsPathRooted(configPath)
                                ? configPath
                                : Path.Combine(AppContext.BaseDirectory, configPath);

            _modelVersion = config["Onnx:ModelVersion"] ?? "clip-vit-b-32";

            _sessionOptions = new SessionOptions
            {
                LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_WARNING,
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
            };

            // Thread sayısını sınırla (CPU için)
            _sessionOptions.InterOpNumThreads = Environment.ProcessorCount;
            _sessionOptions.IntraOpNumThreads = Environment.ProcessorCount;

            // GPU kullanımı (opsiyonel)
            var useGpu = config.GetValue<bool>("Onnx:UseGpu");
            if (useGpu)
            {
                try
                {
                    _sessionOptions.AppendExecutionProvider_DML(0);
                    _logger.LogInformation("DirectML GPU execution provider aktif");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "GPU kullanılamıyor, CPU'ya düşülüyor");
                }
            }

            // Model dosyası kontrolü - lazy loading için sadece uyarı ver
            if (!File.Exists(_modelPath))
            {
                _modelNotFound = true;
                _logger.LogWarning(
                    "ONNX model dosyası bulunamadı: {ModelPath}. " +
                    "Embedding servisi kullanılamayacak. " +
                    "Lütfen CLIP modelini indirin ve models klasörüne yerleştirin.",
                    _modelPath);
            }
            else
            {
                _logger.LogInformation("ONNX model dosyası bulundu: {ModelPath}", _modelPath);
            }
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

                if (_modelNotFound || !File.Exists(_modelPath))
                {
                    throw new InvalidOperationException(
                        $"ONNX model dosyası bulunamadı: {_modelPath}. " +
                        "Lütfen CLIP modelini indirin:\n" +
                        "1. https://huggingface.co/openai/clip-vit-base-patch32 adresinden modeli indirin\n" +
                        "2. Model dosyasını 'models/clip_visual.onnx' olarak kaydedin\n" +
                        "3. Veya Python ile: optimum-cli export onnx --model openai/clip-vit-base-patch32 models/");
                }

                _session = new InferenceSession(_modelPath, _sessionOptions);
                _logger.LogInformation("ONNX modeli yüklendi: {ModelPath}, Version: {Version}",
                    _modelPath, _modelVersion);

                return _session;
            }
        }

        /// <inheritdoc />
        public async Task<float[]> GenerateEmbeddingAsync(Stream imageStream, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();

            using var image = await Image.LoadAsync<Rgb24>(imageStream, ct);
            return ProcessImage(image);
        }

        /// <inheritdoc />
        public async Task<float[]> GenerateEmbeddingFromUrlAsync(string imageUrl, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(imageUrl);
            ct.ThrowIfCancellationRequested();

            _logger.LogDebug("Görsel indiriliyor: {Url}", imageUrl);

            using var response = await _httpClient.GetAsync(imageUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var image = await Image.LoadAsync<Rgb24>(stream, ct);

            return ProcessImage(image);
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
        public async Task<float[]> GenerateEmbeddingFromBytesAsync(byte[] imageBytes, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(imageBytes);
            ct.ThrowIfCancellationRequested();

            using var stream = new MemoryStream(imageBytes);
            using var image = await Image.LoadAsync<Rgb24>(stream, ct);

            return ProcessImage(image);
        }

        private float[] ProcessImage(Image<Rgb24> image)
        {
            // Lazy loading ile session al
            var session = GetSession();

            // 1. Preprocess: Resize + Normalize
            var tensor = PreprocessImage(image);

            // 2. ONNX inference çalıştır
            var inputName = session.InputMetadata.First().Key;
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor(inputName, tensor)
            };

            using var results = session.Run(inputs);
            var output = results.First().AsEnumerable<float>().ToArray();

            // 3. L2 Normalize (cosine similarity için gerekli)
            return L2Normalize(output);
        }

        private static DenseTensor<float> PreprocessImage(Image<Rgb24> image)
        {
            // CLIP için 224x224'e resize (center crop)
            image.Mutate(x => x.Resize(new ResizeOptions
            {
                Size = new Size(ImageSize, ImageSize),
                Mode = ResizeMode.Crop,
                Position = AnchorPositionMode.Center
            }));

            // [1, 3, 224, 224] tensor oluştur (NCHW format)
            var tensor = new DenseTensor<float>([1, 3, ImageSize, ImageSize]);

            for (int y = 0; y < ImageSize; y++)
            {
                for (int x = 0; x < ImageSize; x++)
                {
                    var pixel = image[x, y];

                    // RGB kanalları: [0,255] → [0,1] → normalize with mean/std
                    tensor[0, 0, y, x] = ((pixel.R / 255f) - Mean[0]) / Std[0]; // R
                    tensor[0, 1, y, x] = ((pixel.G / 255f) - Mean[1]) / Std[1]; // G
                    tensor[0, 2, y, x] = ((pixel.B / 255f) - Mean[2]) / Std[2]; // B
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
    }
}
