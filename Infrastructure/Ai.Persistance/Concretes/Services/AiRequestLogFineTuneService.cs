using Ai.Application.DTOs.Ai;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ai.Persistance.Concretes.Services;
/// <summary>
/// AiRequestLog kayıtlarını Qwen için JSONL eğitim datasına dönüştürür.
/// </summary>
public sealed class AiRequestLogFineTuneService : IAiRequestLogFineTuneService
{
    private readonly IAiRequestLogRepository _aiRequestLogRepository;
    private readonly IOptions<AiRequestLogFineTuneOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<AiRequestLogFineTuneService> _logger;

    public AiRequestLogFineTuneService(
        IAiRequestLogRepository aiRequestLogRepository,
        IOptions<AiRequestLogFineTuneOptions> options,
        IHostEnvironment hostEnvironment,
        ILogger<AiRequestLogFineTuneService> logger)
    {
        ArgumentNullException.ThrowIfNull(aiRequestLogRepository);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        ArgumentNullException.ThrowIfNull(logger);

        _aiRequestLogRepository = aiRequestLogRepository;
        _options = options;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<AiRequestLogFineTunePrepareResponse> PrepareQwenDatasetAsync(
        AiRequestLogFineTunePrepareRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CompanyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(request.CompanyId));

        var options = _options.Value;
        var take = ResolveTake(request.Take, options);

        var logs = await _aiRequestLogRepository
            .GetWhere(x => x.CompanyId == request.CompanyId && x.IsSuccess, tracking: false)
            .OrderByDescending(x => x.CreatedDate)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (logs.Count == 0)
        {
            return new AiRequestLogFineTunePrepareResponse(
                Success: false,
                ExportedSampleCount: 0,
                SkippedSampleCount: 0,
                DatasetPath: string.Empty,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Eğitim için uygun başarılı AiRequestLog kaydı bulunamadı.");
        }

        var datasetLines = new List<string>(logs.Count);
        var skipped = 0;

        foreach (var log in logs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(log.RequestBody) || string.IsNullOrWhiteSpace(log.ResponseBody))
            {
                skipped++;
                continue;
            }

            var sample = BuildTrainingSample(log.RequestBody, log.ResponseBody, options.MaxRequestChars, options.MaxResponseChars);
            datasetLines.Add(JsonSerializer.Serialize(sample));
        }

        if (datasetLines.Count == 0)
        {
            return new AiRequestLogFineTunePrepareResponse(
                Success: false,
                ExportedSampleCount: 0,
                SkippedSampleCount: skipped,
                DatasetPath: string.Empty,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Log kayıtları bulundu ancak eğitim örneği üretilemedi.");
        }

        var datasetPath = await SaveDatasetAsync(request.CompanyId, datasetLines, cancellationToken).ConfigureAwait(false);

        var executeTrainer = request.ExecuteTrainer ?? options.ExecuteTrainerByDefault;
        if (!executeTrainer)
        {
            return new AiRequestLogFineTunePrepareResponse(
                Success: true,
                ExportedSampleCount: datasetLines.Count,
                SkippedSampleCount: skipped,
                DatasetPath: datasetPath,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Dataset üretildi. Trainer çalıştırılmadı.");
        }

        if (string.IsNullOrWhiteSpace(options.TrainerCommand))
        {
            return new AiRequestLogFineTunePrepareResponse(
                Success: false,
                ExportedSampleCount: datasetLines.Count,
                SkippedSampleCount: skipped,
                DatasetPath: datasetPath,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Dataset üretildi ancak AiRequestLogFineTune:TrainerCommand tanımlı olmadığı için trainer çalıştırılamadı.");
        }

        var trainerResult = await ExecuteTrainerAsync(
            options.TrainerCommand,
            request.CompanyId,
            datasetPath,
            options.TrainerTimeoutSeconds,
            cancellationToken).ConfigureAwait(false);

        var success = trainerResult.ExitCode == 0;

        return new AiRequestLogFineTunePrepareResponse(
            Success: success,
            ExportedSampleCount: datasetLines.Count,
            SkippedSampleCount: skipped,
            DatasetPath: datasetPath,
            TrainerExecuted: true,
            TrainerExitCode: trainerResult.ExitCode,
            TrainerOutput: trainerResult.Output,
            Message: success
                ? "Dataset üretildi ve trainer başarıyla çalıştı."
                : "Dataset üretildi ancak trainer başarısız oldu.");
    }

    private async Task<string> SaveDatasetAsync(Guid companyId, List<string> datasetLines, CancellationToken cancellationToken)
    {
        var outputDirectory = ResolveOutputDirectory(_options.Value.DatasetOutputDirectory, _hostEnvironment.ContentRootPath);
        Directory.CreateDirectory(outputDirectory);

        var fileName = $"ai-requestlog-qwen-train-{companyId:N}-{DateTime.UtcNow:yyyyMMddHHmmss}.jsonl";
        var fullPath = Path.Combine(outputDirectory, fileName);

        await File.WriteAllLinesAsync(fullPath, datasetLines, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("AiRequestLog fine-tune dataset üretildi. Path={Path}, SampleCount={SampleCount}", fullPath, datasetLines.Count);
        return fullPath;
    }

    private async Task<(int? ExitCode, string Output)> ExecuteTrainerAsync(
        string commandTemplate,
        Guid companyId,
        string datasetPath,
        int timeoutSeconds,
        CancellationToken cancellationToken)
    {
        var command = commandTemplate
            .Replace("{datasetPath}", datasetPath, StringComparison.OrdinalIgnoreCase)
            .Replace("{companyId}", companyId.ToString(), StringComparison.OrdinalIgnoreCase);

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"{command}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        if (!process.Start())
            throw new InvalidOperationException("Trainer süreci başlatılamadı.");

        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, timeoutSeconds)));

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
                throw;

            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                _logger.LogWarning("AiRequestLog trainer süreci timeout sonrası sonlandırılırken process zaten kapanmıştı.");
            }

            var timeoutOutput = await outputTask.ConfigureAwait(false);
            var timeoutError = await errorTask.ConfigureAwait(false);
            var mergedTimeoutOutput = string.Concat(timeoutOutput, Environment.NewLine, timeoutError).Trim();

            _logger.LogError("AiRequestLog trainer komutu timeout oldu. Command={Command}", command);
            return (null, string.IsNullOrWhiteSpace(mergedTimeoutOutput)
                ? "Trainer komutu timeout oldu."
                : mergedTimeoutOutput);
        }

        var stdout = await outputTask.ConfigureAwait(false);
        var stderr = await errorTask.ConfigureAwait(false);
        var mergedOutput = string.Concat(stdout, Environment.NewLine, stderr).Trim();

        return (process.ExitCode, mergedOutput);
    }

    private static object BuildTrainingSample(string requestBody, string responseBody, int maxRequestChars, int maxResponseChars)
    {
        var normalizedRequest = TrimToLength(NormalizeJson(requestBody), Math.Max(500, maxRequestChars));
        var normalizedResponse = TrimToLength(NormalizeJson(responseBody), Math.Max(500, maxResponseChars));

        return new
        {
            messages = new[]
            {
                new { role = "system", content = "Sen bir AI asistanısın. Kullanıcı talebine kısa, doğru ve uygulanabilir cevap ver." },
                new { role = "user", content = normalizedRequest },
                new { role = "assistant", content = normalizedResponse }
            }
        };
    }

    private static string NormalizeJson(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        try
        {
            using var document = JsonDocument.Parse(value);
            return JsonSerializer.Serialize(document.RootElement);
        }
        catch (JsonException)
        {
            return value.Trim();
        }
    }

    private static int ResolveTake(int? requestedTake, AiRequestLogFineTuneOptions options)
    {
        var take = requestedTake ?? options.DefaultTake;

        if (take <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedTake), "Take değeri 0'dan büyük olmalıdır.");

        return Math.Min(take, Math.Max(1, options.MaxTake));
    }

    private static string ResolveOutputDirectory(string configuredPath, string contentRootPath)
    {
        if (Path.IsPathRooted(configuredPath))
            return configuredPath;

        return Path.Combine(contentRootPath, configuredPath);
    }

    private static string TrimToLength(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength)
            return value;

        return value[..maxLength];
    }
}
