#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Deploy;
using Application.Services;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Terminaldeki yayın aracının (client reposunda tools/publish/api.js) gönderdiği dosyaları API'nin kendi
    /// klasörüne yazar.
    /// </summary>
    public class ApiPublishService : IApiPublishService
    {
        // Yayın kayıtları API klasöründe durur (client sitesinde dururlarsa herkese açık olurlar)
        private const string DeployFolderName = "_deploy";

        // Değişen dosyaların eski hâlleri _deploy/api-backup/<tarih> altına taşınır; API yeni sürümle açılmazsa dosyalar
        // buradan elle geri konur
        private const string BackupFolderName = "api-backup";
        private const int KeptBackupCount = 3;

        // Zip bombasına karşı: paketin açılmış toplam boyutu bunu aşamaz (Windows dışı runtime'lar hariç publish ~110 MB)
        private const long MaxExtractedSize = 512L * 1024 * 1024;

        // Sunucuya özel ya da sunucuda üretilen dosyalar (ayarlar, loglar, yüklenen / üretilen dosyalar): pakette olsa da yazılmaz,
        // karşılaştırmaya da girmez. appsettings*.json ayrıca IsAppSettings ile korunur.
        private static readonly string[] ProtectedFiles = { "web.config", "app_offline.htm" };
        private static readonly string[] ProtectedFolders =
        {
            "logs/",
            "App_Data/",
            "wwwroot/uploads/",
            "wwwroot/public/",
            DeployFolderName + "/",
        };

        // Aynı anda iki yayın aynı dosyaları taşımasın
        private static readonly SemaphoreSlim PublishLock = new(1, 1);

        // Sürecin başlama zamanı; yayın aracı API'nin yayından sonra yeniden başladığını bundan anlar
        private static readonly DateTime ProcessStartedAt = Process.GetCurrentProcess().StartTime.ToUniversalTime();

        private static string RootPath =>
            Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        /// <inheritdoc />
        public async Task<ApiDiffResponse> GetChangedFilesAsync(ApiDiffRequest request)
        {
            string rootPath = RootPath;
            List<string> changedFiles = new();
            foreach (DeployFileHash file in request.Files)
            {
                string relativePath = NormalizePath(file.Path);
                if (IsProtected(relativePath))
                {
                    continue;
                }

                if (!await IsSameFileAsync(GetFullPath(rootPath, relativePath), file))
                {
                    changedFiles.Add(relativePath);
                }
            }

            return new ApiDiffResponse(
                changedFiles,
                ProcessStartedAt,
                GetMainAssemblyDate(),
                Assembly.GetEntryAssembly()?.GetName().Version?.ToString());
        }

        /// <inheritdoc />
        public async Task<PublishApiResponse> PublishApiAsync(Stream package)
        {
            if (!package.CanRead || (package.CanSeek && package.Length == 0))
            {
                throw AppErrors.DeployPackageMissing;
            }
            if (!await PublishLock.WaitAsync(TimeSpan.Zero))
            {
                throw AppErrors.DeployInProgress;
            }

            try
            {
                return await WritePackageAsync(package);
            }
            finally
            {
                PublishLock.Release();
            }
        }

        private static async Task<PublishApiResponse> WritePackageAsync(Stream package)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            string rootPath = RootPath;

            using ZipArchive archive = OpenArchive(package);

            // Paket yazmaya başlamadan önce baştan sona doğrulanır; hatalı pakette API klasörüne hiç dokunulmaz
            List<(ZipArchiveEntry Entry, string RelativePath, string FullPath)> files = new();
            int skippedFileCount = 0;
            long extractedSize = 0;
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue; // klasör girdisi
                }

                string relativePath = NormalizePath(entry.FullName);
                if (IsProtected(relativePath))
                {
                    skippedFileCount++;
                    continue;
                }

                extractedSize += entry.Length;
                files.Add((entry, relativePath, GetFullPath(rootPath, relativePath)));
            }

            if (files.Count == 0)
            {
                throw AppErrors.DeployPackageInvalid("yazılacak dosya yok.");
            }
            if (extractedSize > MaxExtractedSize)
            {
                throw AppErrors.DeployPackageInvalid("açılmış boyutu 512 MB'ı aşıyor.");
            }

            string backupRoot = Path.Combine(rootPath, DeployFolderName, BackupFolderName);
            DeleteOldBackups(backupRoot);
            string backupPath = Path.Combine(backupRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss"));

            // Çalışan API'nin DLL'lerinin üzerine yazılamaz ama adı değiştirilebilir: eski dosya yedeğe taşınır, yenisi
            // boşalan yere yazılır. Bir dosyada hata olursa o ana kadar yapılanlar geri alınır.
            Dictionary<string, string> movedFiles = new(StringComparer.OrdinalIgnoreCase);
            List<string> touchedFiles = new();
            try
            {
                foreach (var file in files)
                {
                    if (File.Exists(file.FullPath))
                    {
                        string backupFilePath = Path.Combine(backupPath, file.RelativePath);
                        Directory.CreateDirectory(Path.GetDirectoryName(backupFilePath)!);
                        File.Move(file.FullPath, backupFilePath);
                        movedFiles[file.FullPath] = backupFilePath;
                    }
                    touchedFiles.Add(file.FullPath);

                    await ExtractAsync(file.Entry, file.FullPath);
                }
            }
            catch
            {
                RestoreFiles(touchedFiles, movedFiles);
                throw;
            }

            return new PublishApiResponse(
                rootPath,
                files.Count,
                skippedFileCount,
                movedFiles.Count > 0 ? backupPath : null,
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

        private static async Task ExtractAsync(ZipArchiveEntry entry, string fullPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await using Stream source = entry.Open();
            await using FileStream target = new(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await source.CopyToAsync(target);
        }

        private static DateTime? GetMainAssemblyDate()
        {
            string? location = Assembly.GetEntryAssembly()?.Location;
            return string.IsNullOrEmpty(location) || !File.Exists(location)
                ? null
                : File.GetLastWriteTimeUtc(location);
        }

        private static string NormalizePath(string path) => path.Replace('\\', '/').TrimStart('/');

        private static string GetFullPath(string rootPath, string relativePath)
        {
            string fullPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
            if (!fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
            {
                throw AppErrors.DeployPackageInvalid($"dosya API klasörünün dışına yazılmak istiyor: {relativePath}");
            }
            return fullPath;
        }

        private static bool IsProtected(string relativePath) =>
            ProtectedFiles.Contains(relativePath, StringComparer.OrdinalIgnoreCase)
            || IsAppSettings(relativePath)
            || ProtectedFolders.Any(folder => relativePath.StartsWith(folder, StringComparison.OrdinalIgnoreCase));

        // appsettings.json, appsettings.Development.json vb. (yalnız kök klasörde)
        private static bool IsAppSettings(string relativePath) =>
            !relativePath.Contains('/')
            && relativePath.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase)
            && relativePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

        private static async Task<bool> IsSameFileAsync(string fullPath, DeployFileHash file)
        {
            FileInfo info = new(fullPath);
            if (!info.Exists || info.Length != file.Size)
            {
                return false;
            }

            await using FileStream stream = new(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            byte[] hash = await SHA256.HashDataAsync(stream);
            return Convert.ToHexString(hash).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
        }

        // Yarım kalan yayını geri alır: yeni (ya da yarım yazılmış) dosya silinir, eski dosya yerine konur
        private static void RestoreFiles(List<string> touchedFiles, Dictionary<string, string> movedFiles)
        {
            foreach (string fullPath in touchedFiles)
            {
                try
                {
                    if (File.Exists(fullPath))
                    {
                        File.Delete(fullPath);
                    }
                    if (movedFiles.TryGetValue(fullPath, out string? backupFilePath))
                    {
                        File.Move(backupFilePath, fullPath);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Geri konamayan dosya yedek klasöründe kalır; yayının asıl hatası çağırana iletilir
                }
            }
        }

        // Son yedekler tutulur (yeni yedekle birlikte KeptBackupCount), eskiler silinir. Yeniden başlamamış bir sürecin
        // yüklediği dosya silinemezse o yedek bir sonraki yayına kalır.
        private static void DeleteOldBackups(string backupRoot)
        {
            if (!Directory.Exists(backupRoot))
            {
                return;
            }

            IEnumerable<string> oldBackups = Directory
                .GetDirectories(backupRoot)
                .OrderByDescending(folder => folder, StringComparer.Ordinal)
                .Skip(KeptBackupCount - 1);
            foreach (string folder in oldBackups)
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Silinemeyen yedek sonraki yayında yeniden denenir
                }
            }
        }
    }
}
