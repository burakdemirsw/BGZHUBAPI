using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services.Nebim;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Nebim execution log kayıtlarını yerel planner için JSONL eğitim datasına dönüştürür.
/// </summary>
public sealed class NebimPlannerTrainingService : INebimPlannerTrainingService
{
    private const string MsgProceduresSql = @"
SELECT TOP (@top)
    ProcedureName = p.name,
    ProcedureDefinition = OBJECT_DEFINITION(p.object_id)
FROM sys.procedures p
WHERE p.name LIKE 'MSG[_]%'
  AND OBJECT_DEFINITION(p.object_id) IS NOT NULL
ORDER BY p.name;";

    private readonly INebimQueryExecutionLogRepository _executionLogRepository;
    private readonly INebimConnectionResolver _connectionResolver;
    private readonly IOptions<NebimPlannerTrainingOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<NebimPlannerTrainingService> _logger;

    public NebimPlannerTrainingService(
        INebimQueryExecutionLogRepository executionLogRepository,
        INebimConnectionResolver connectionResolver,
        IOptions<NebimPlannerTrainingOptions> options,
        IHostEnvironment hostEnvironment,
        ILogger<NebimPlannerTrainingService> logger)
    {
        ArgumentNullException.ThrowIfNull(executionLogRepository);
        ArgumentNullException.ThrowIfNull(connectionResolver);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        ArgumentNullException.ThrowIfNull(logger);

        _executionLogRepository = executionLogRepository;
        _connectionResolver = connectionResolver;
        _options = options;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<NebimPlannerTrainingResponse> TrainFromExecutionLogsAsync(
        NebimPlannerTrainingRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CompanyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(request.CompanyId));

        var effectiveTake = ResolveTake(request.Take, _options.Value);

        var logs = await _executionLogRepository
            .GetSuccessfulForTrainingAsync(request.CompanyId, effectiveTake, cancellationToken)
            .ConfigureAwait(false);

        if (logs.Count == 0)
        {
            return new NebimPlannerTrainingResponse(
                Success: false,
                ExportedSampleCount: 0,
                SkippedSampleCount: 0,
                DatasetPath: string.Empty,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Eğitim için uygun başarılı execution log kaydı bulunamadı.");
        }

        var datasetLines = new List<string>(logs.Count);
        var skipped = 0;

        foreach (var log in logs)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (log.NebimQuery is null
                || string.IsNullOrWhiteSpace(log.NebimQuery.QueryText)
                || string.IsNullOrWhiteSpace(log.RequestJson))
            {
                skipped++;
                continue;
            }

            var sample = BuildTrainingSample(log);
            datasetLines.Add(JsonSerializer.Serialize(sample));
        }

        var msgProcedureSampleCount = 0;
        if (_options.Value.IncludeMsgProcedures)
        {
            var msgSamples = await ReadMsgProcedureSamplesAsync(
                    request.CompanyId,
                    _options.Value.MaxMsgProcedures,
                    _options.Value.MaxProcedureDefinitionLength,
                    cancellationToken)
                .ConfigureAwait(false);

            foreach (var sample in msgSamples)
                datasetLines.Add(JsonSerializer.Serialize(sample));

            msgProcedureSampleCount = msgSamples.Count;
        }

        if (datasetLines.Count == 0)
        {
            return new NebimPlannerTrainingResponse(
                Success: false,
                ExportedSampleCount: 0,
                SkippedSampleCount: skipped,
                DatasetPath: string.Empty,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Log kayıtları bulundu ancak eğitim örneği üretilemedi. RequestJson veya QueryText eksik olabilir.");
        }

        var datasetPath = await SaveDatasetAsync(request.CompanyId, datasetLines, cancellationToken).ConfigureAwait(false);

        var executeTrainer = request.ExecuteTrainer ?? _options.Value.ExecuteTrainerByDefault;
        if (!executeTrainer)
        {
            return new NebimPlannerTrainingResponse(
                Success: true,
                ExportedSampleCount: datasetLines.Count,
                SkippedSampleCount: skipped,
                DatasetPath: datasetPath,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: BuildSuccessMessage(msgProcedureSampleCount, trainerExecuted: false));
        }

        var commandTemplate = _options.Value.TrainerCommand;
        if (string.IsNullOrWhiteSpace(commandTemplate))
        {
            return new NebimPlannerTrainingResponse(
                Success: false,
                ExportedSampleCount: datasetLines.Count,
                SkippedSampleCount: skipped,
                DatasetPath: datasetPath,
                TrainerExecuted: false,
                TrainerExitCode: null,
                TrainerOutput: null,
                Message: "Dataset üretildi ancak NebimPlannerTraining:TrainerCommand tanımlı olmadığı için trainer çalıştırılamadı.");
        }

        var trainerResult = await ExecuteTrainerAsync(
            commandTemplate,
            request.CompanyId,
            datasetPath,
            _options.Value.TrainerTimeoutSeconds,
            cancellationToken).ConfigureAwait(false);

        var success = trainerResult.ExitCode == 0;

        return new NebimPlannerTrainingResponse(
            Success: success,
            ExportedSampleCount: datasetLines.Count,
            SkippedSampleCount: skipped,
            DatasetPath: datasetPath,
            TrainerExecuted: true,
            TrainerExitCode: trainerResult.ExitCode,
            TrainerOutput: trainerResult.Output,
            Message: success
                ? BuildSuccessMessage(msgProcedureSampleCount, trainerExecuted: true)
                : "Dataset üretildi ancak trainer başarısız oldu.");
    }

    private async Task<List<object>> ReadMsgProcedureSamplesAsync(
        Guid companyId,
        int maxProcedures,
        int maxProcedureDefinitionLength,
        CancellationToken cancellationToken)
    {
        var effectiveTop = Math.Max(1, maxProcedures);
        var effectiveDefinitionLength = Math.Max(500, maxProcedureDefinitionLength);

        var connectionString = await _connectionResolver.ResolveAsync(companyId, cancellationToken).ConfigureAwait(false);
        await using var connection = new SqlConnection(connectionString);

        var command = new CommandDefinition(
            MsgProceduresSql,
            new { top = effectiveTop },
            cancellationToken: cancellationToken,
            commandTimeout: 120);

        var procedures = (await connection.QueryAsync<MsgProcedureRow>(command).ConfigureAwait(false)).ToList();
        if (procedures.Count == 0)
            return [];

        var samples = new List<object>(procedures.Count);
        foreach (var row in procedures)
        {
            if (string.IsNullOrWhiteSpace(row.ProcedureName) || string.IsNullOrWhiteSpace(row.ProcedureDefinition))
                continue;

            samples.Add(BuildTrainingSampleFromProcedure(row, effectiveDefinitionLength));
        }

        _logger.LogInformation(
            "Train-local için Nebim DB'den MSG_ prosedürleri eklendi. CompanyId={CompanyId}, ProcedureCount={ProcedureCount}",
            companyId,
            samples.Count);

        return samples;
    }

    private async Task<string> SaveDatasetAsync(Guid companyId, List<string> datasetLines, CancellationToken cancellationToken)
    {
        var outputDirectory = ResolveOutputDirectory(_options.Value.DatasetOutputDirectory, _hostEnvironment.ContentRootPath);
        Directory.CreateDirectory(outputDirectory);

        var fileName = $"nebim-planner-train-{companyId:N}-{DateTime.UtcNow:yyyyMMddHHmmss}.jsonl";
        var fullPath = Path.Combine(outputDirectory, fileName);

        await File.WriteAllLinesAsync(fullPath, datasetLines, Encoding.UTF8, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Nebim planner training dataset üretildi. Path={Path}, SampleCount={SampleCount}", fullPath, datasetLines.Count);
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

        command = TryResolvePythonExecutable(command);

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
            }

            var timeoutOutput = await outputTask.ConfigureAwait(false);
            var timeoutError = await errorTask.ConfigureAwait(false);
            var mergedTimeoutOutput = string.Concat(timeoutOutput, Environment.NewLine, timeoutError).Trim();

            _logger.LogError("Trainer komutu timeout oldu. Command={Command}", command);
            return (null, string.IsNullOrWhiteSpace(mergedTimeoutOutput) ? "Trainer timeout." : mergedTimeoutOutput);
        }

        var output = await outputTask.ConfigureAwait(false);
        var error = await errorTask.ConfigureAwait(false);
        var mergedOutput = string.Concat(output, Environment.NewLine, error).Trim();

        _logger.LogInformation(
            "Trainer komutu tamamlandı. ExitCode={ExitCode}, DatasetPath={DatasetPath}",
            process.ExitCode,
            datasetPath);

        return (process.ExitCode, mergedOutput);
    }

    private string TryResolvePythonExecutable(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return command;

        const string pythonToken = "python";
        if (!command.StartsWith(pythonToken, StringComparison.OrdinalIgnoreCase))
            return command;

        var rest = command.Length == pythonToken.Length
            ? string.Empty
            : command[pythonToken.Length..].TrimStart();

        var candidates = new List<string>();

        var pythonFromEnv = Environment.GetEnvironmentVariable("PYTHON_EXE");
        if (!string.IsNullOrWhiteSpace(pythonFromEnv))
            candidates.Add(pythonFromEnv);

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        AddPythonInstallCandidates(candidates, Path.Combine(localAppData, "Programs", "Python"));

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        AddPythonInstallCandidates(candidates, programFiles);

        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        AddPythonInstallCandidates(candidates, programFilesX86);

        var pythonExecutable = candidates
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path.Trim('"'))
            .FirstOrDefault(File.Exists);

        if (string.IsNullOrWhiteSpace(pythonExecutable))
            return command;

        _logger.LogInformation("Trainer için Python executable bulundu: {PythonPath}", pythonExecutable);

        return string.IsNullOrWhiteSpace(rest)
            ? $"& '{pythonExecutable}'"
            : $"& '{pythonExecutable}' {rest}";
    }

    private static void AddPythonInstallCandidates(List<string> candidates, string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            return;

        var directPython = Path.Combine(rootPath, "python.exe");
        candidates.Add(directPython);

        IEnumerable<string> pythonDirectories;
        try
        {
            pythonDirectories = Directory.EnumerateDirectories(rootPath, "Python*");
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        foreach (var directory in pythonDirectories.OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase))
            candidates.Add(Path.Combine(directory, "python.exe"));
    }

    private static object BuildTrainingSample(Domain.Entities.NebimQueryExecutionLog log)
    {
        var userContent = BuildUserPrompt(log);
        var assistantContent = BuildAssistantPrompt(log);

        return new
        {
            messages = new[]
            {
                new { role = "system", content = "Sen Nebim planner modelisin. Tool bağlamını SQL ve PlanJson taslağına çevir." },
                new { role = "user", content = userContent },
                new { role = "assistant", content = assistantContent }
            }
        };
    }

    private static object BuildTrainingSampleFromProcedure(MsgProcedureRow row, int maxProcedureDefinitionLength)
    {
        var definition = TrimToLength(row.ProcedureDefinition!, maxProcedureDefinitionLength);
        var userContent = $"""
Source: MSG Procedure
ProcedureName: {row.ProcedureName}
ProcedureSql: {definition}

Bu prosedürü referans alarak SQL/PlanJson taslağı üret.
""";

        var assistantPayload = new
        {
            sqlDraft = definition,
            planDraft = new
            {
                sourceProcedure = row.ProcedureName,
                note = "MSG_ procedure derived sample"
            }
        };

        return new
        {
            messages = new[]
            {
                new { role = "system", content = "Sen Nebim planner modelisin. Tool bağlamını SQL ve PlanJson taslağına çevir." },
                new { role = "user", content = userContent },
                new { role = "assistant", content = JsonSerializer.Serialize(assistantPayload) }
            }
        };
    }

    private static string BuildUserPrompt(Domain.Entities.NebimQueryExecutionLog log)
    {
        var description = string.IsNullOrWhiteSpace(log.NebimQuery.ToolDescription)
            ? "Açıklama yok"
            : log.NebimQuery.ToolDescription;

        return $"""
ToolName: {log.ToolName}
QueryKey: {log.QueryKey}
RouteType: {log.RouteType}
Description: {description}
ArgumentsJson: {NormalizeJson(log.RequestJson)}

Bu tool çağrısı için SQL/PlanJson taslağı üret.
""";
    }

    private static string BuildAssistantPrompt(Domain.Entities.NebimQueryExecutionLog log)
    {
        var assistantPayload = new
        {
            sqlDraft = log.NebimQuery.QueryText,
            planDraft = new
            {
                toolName = log.ToolName,
                queryKey = log.QueryKey,
                routeType = log.RouteType,
                argumentsJson = NormalizeJson(log.RequestJson),
                expectedRowCount = log.RowCount,
                schemaHint = log.NebimQuery.SchemaJson
            }
        };

        return JsonSerializer.Serialize(assistantPayload);
    }

    private static string NormalizeJson(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "{}";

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

    private static int ResolveTake(int? requestedTake, NebimPlannerTrainingOptions options)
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

    private static string BuildSuccessMessage(int msgProcedureSampleCount, bool trainerExecuted)
    {
        if (msgProcedureSampleCount <= 0)
            return trainerExecuted ? "Dataset üretildi ve trainer başarıyla çalıştı." : "Dataset üretildi. Trainer çalıştırılmadı.";

        return trainerExecuted
            ? $"Dataset üretildi, {msgProcedureSampleCount} adet MSG_ prosedür örneği eklendi ve trainer başarıyla çalıştı."
            : $"Dataset üretildi, {msgProcedureSampleCount} adet MSG_ prosedür örneği eklendi. Trainer çalıştırılmadı.";
    }

    private static string TrimToLength(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;

        return value[..maxLength];
    }

    private sealed record MsgProcedureRow(string? ProcedureName, string? ProcedureDefinition);
}
