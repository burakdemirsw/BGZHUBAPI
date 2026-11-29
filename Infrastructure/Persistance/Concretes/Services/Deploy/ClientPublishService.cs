#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Deploy;
using Application.Services;
using Domain.Exceptions;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Terminaldeki yayın aracının (client reposunda tools/publish/client.js) gönderdiği client paketini client
    /// sitesinin klasörüne açar.
    /// </summary>
    public class ClientPublishService : IClientPublishService
    {
        private const string IndexFileName = "index.html";

        // Son iki yayının dosya listesi. Eski JS dosyaları hemen silinirse sayfası açık kalan kullanıcı başka ekrana
        // geçerken dosyayı bulamaz; bu yüzden bir dosya ancak iki yayın sonra silinir. Liste client sitesinde dursa
        // herkese açık olurdu, API klasöründe (_deploy, API yayınına girmez) tutulur.
        private static readonly string ManifestPath =
            Path.Combine(AppContext.BaseDirectory, "_deploy", "client-manifest.json");

        // Zip bombasına karşı: paketin açılmış toplam boyutu bunu aşamaz (build çıktısı ~15 MB)
        private const long MaxExtractedSize = 512L * 1024 * 1024;

        private static readonly SemaphoreSlim PublishLock = new(1, 1);
        private static readonly JsonSerializerOptions ManifestJsonOptions = new() { WriteIndented = true };

        // appsettings.json sunucuda değişince API yeniden başlatılmadan yeni ayar okunur
        private readonly IOptionsMonitor<DeploySettings> _deploySettings;

        public ClientPublishService(IOptionsMonitor<DeploySettings> deploySettings)
        {
            _deploySettings = deploySettings;
        }

        /// <inheritdoc />
        public async Task<PublishClientResponse> PublishClientAsync(Stream package, string? version)
        {
            if (!package.CanRead || (package.CanSeek && package.Length == 0))
            {
                throw AppErrors.DeployPackageMissing;
            }

            string clientFolder = GetClientFolder();
            if (!await PublishLock.WaitAsync(TimeSpan.Zero))
            {
                throw AppErrors.DeployInProgress;
            }

            try
            {
                return await WritePackageAsync(package, clientFolder, version);
            }
            finally
            {
                PublishLock.Release();
            }
        }

        private string GetClientFolder()
        {
            string? clientFolder = _deploySettings.CurrentValue.ClientFolderPath?.Trim();
            if (string.IsNullOrEmpty(clientFolder))
            {
                throw AppErrors.DeployClientFolderNotConfigured;
            }
            if (!Directory.Exists(clientFolder))
            {
                throw AppErrors.DeployClientFolderNotFound(clientFolder);
            }

            // Yanlış yazılmış ayar API'nin kendi klasörünü client sanmasın
            string apiFolder = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
            if (Path.GetFullPath(clientFolder).TrimEnd(Path.DirectorySeparatorChar)
                .Equals(apiFolder, StringComparison.OrdinalIgnoreCase))
            {
                throw AppErrors.DeployPackageInvalid("Deploy:ClientFolderPath API'nin kendi klasörünü gösteriyor.");
            }
            return clientFolder;
        }

        private static async Task<PublishClientResponse> WritePackageAsync(Stream package, string clientFolder, string? version)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            string rootPath =
                Path.GetFullPath(clientFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            using ZipArchive archive = OpenArchive(package);

            // Paket yazmaya başlamadan önce baştan sona doğrulanır; hatalı pakette canlı klasöre hiç dokunulmaz
            List<(ZipArchiveEntry Entry, string RelativePath, string FullPath)> files = new();
            int skippedFileCount = 0;
            long extractedSize = 0;
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue; // klasör girdisi
                }

                string relativePath = entry.FullName.Replace('\\', '/').TrimStart('/');
                if (IsProtected(relativePath))
                {
                    skippedFileCount++;
                    continue;
                }

                string fullPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
                if (!fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
                {
                    throw AppErrors.DeployPackageInvalid($"dosya client klasörünün dışına yazılmak istiyor: {entry.FullName}");
                }

                extractedSize += entry.Length;
                files.Add((entry, relativePath, fullPath));
            }

            if (!files.Any(f => IsIndexFile(f.RelativePath)))
            {
                throw AppErrors.DeployPackageInvalid("pakette index.html yok.");
            }
            if (extractedSize > MaxExtractedSize)
            {
                throw AppErrors.DeployPackageInvalid("açılmış boyutu 512 MB'ı aşıyor.");
            }

            // index.html en son yazılır: yazma sürerken sayfayı açan kullanıcı henüz yazılmamış JS dosyasına düşmesin
            foreach (var file in files.OrderBy(f => IsIndexFile(f.RelativePath)))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file.FullPath)!);
                await using Stream source = file.Entry.Open();
                await using FileStream target = new(file.FullPath, FileMode.Create, FileAccess.Write, FileShare.None);
                await source.CopyToAsync(target);
            }

            int deletedFileCount = await DeleteOldFilesAsync(
                rootPath,
                files.Select(f => f.RelativePath).ToList(),
                version);

            return new PublishClientResponse(
                clientFolder,
                files.Count,
                skippedFileCount,
                deletedFileCount,
                stopwatch.ElapsedMilliseconds);
        }

        private static ZipArchive OpenArchive(Stream package)
        {
            try
            {
                return new ZipArchive(package, ZipArchiveMode.Read);
            }
            catch (InvalidDataException)
            {
                throw AppErrors.DeployPackageInvalid("zip dosyası okunamadı.");
            }
        }

        // web.config sunucuya özel olabilir (URL rewrite, başlıklar): paket içerse de yazılmaz ve silinmez
        private static bool IsProtected(string relativePath) =>
            relativePath.Equals("web.config", StringComparison.OrdinalIgnoreCase);

        private static bool IsIndexFile(string relativePath) =>
            relativePath.Equals(IndexFileName, StringComparison.OrdinalIgnoreCase);

        // Yalnız bu uçla yazılmış dosyalar silinir: elle atılmış ya da sunucuya özel dosyalar listede olmadığı için
        // kalır. Silinen, iki yayın önceki pakette olup ne önceki ne de yeni pakette bulunan dosyadır.
        private static async Task<int> DeleteOldFilesAsync(string rootPath, List<string> packageFiles, string? version)
        {
            PublishManifest manifest = File.Exists(ManifestPath)
                ? JsonSerializer.Deserialize<PublishManifest>(await File.ReadAllTextAsync(ManifestPath)) ?? new()
                : new();

            // Client klasörü ayarı değiştiyse eski liste başka klasörün dosyalarıdır, yeni klasörde silme yapılmaz
            if (!string.Equals(manifest.ClientFolderPath, rootPath, StringComparison.OrdinalIgnoreCase))
            {
                manifest = new PublishManifest { ClientFolderPath = rootPath };
            }

            HashSet<string> keptFiles = new(packageFiles.Concat(manifest.Current), StringComparer.OrdinalIgnoreCase);
            int deletedFileCount = 0;
            foreach (string relativePath in manifest.Previous)
            {
                if (keptFiles.Contains(relativePath) || IsProtected(relativePath))
                {
                    continue;
                }

                string fullPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
                if (fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    deletedFileCount++;
                }
            }

            manifest.Version = version;
            manifest.PublishedAt = DateTime.Now;
            manifest.Previous = manifest.Current;
            manifest.Current = packageFiles;
            Directory.CreateDirectory(Path.GetDirectoryName(ManifestPath)!);
            await File.WriteAllTextAsync(ManifestPath, JsonSerializer.Serialize(manifest, ManifestJsonOptions));
            return deletedFileCount;
        }

        private sealed class PublishManifest
        {
            public string? ClientFolderPath { get; set; }
            public string? Version { get; set; }
            public DateTime? PublishedAt { get; set; }
            public List<string> Current { get; set; } = new();
            public List<string> Previous { get; set; } = new();
        }
    }
}
