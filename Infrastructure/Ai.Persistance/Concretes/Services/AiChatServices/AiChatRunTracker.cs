#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <inheritdoc />
public sealed class AiChatRunTracker : IAiChatRunTracker
{
    private readonly ConcurrentDictionary<Guid, Run> _runs = new();

    /// <inheritdoc />
    public IAiChatRun Begin(Guid conversationId, Guid? userId, Action<AiChatStep> onStep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(onStep);

        var run = new Run(userId, onStep, cancellationToken, ended => _runs.TryRemove(new KeyValuePair<Guid, Run>(conversationId, ended)));
        _runs[conversationId] = run;
        return run;
    }

    /// <inheritdoc />
    public AiChatProgress? Find(Guid conversationId, Guid userId)
        => _runs.TryGetValue(conversationId, out var run)
            ? new AiChatProgress(run.Snapshot(), run.ElapsedMs, run.UserId == userId && !run.IsStopRequested)
            : null;

    /// <inheritdoc />
    public bool TryStop(Guid conversationId, Guid userId)
        => _runs.TryGetValue(conversationId, out var run) && run.UserId == userId && run.TryStop();

    private sealed class Run : IAiChatRun
    {
        private const int MaxSteps = 60;
        private const int MaxTextLength = 300;

        private readonly object _sync = new();
        private readonly List<AiChatStep> _steps = [];
        private readonly Dictionary<string, long> _startedAt = new(StringComparer.Ordinal);
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private readonly CancellationTokenSource _cancellation;
        private readonly Action<AiChatStep> _onStep;
        private readonly Action<Run> _onEnded;
        private bool _isEnded;

        public Run(Guid? userId, Action<AiChatStep> onStep, CancellationToken cancellationToken, Action<Run> onEnded)
        {
            UserId = userId;
            _onStep = onStep;
            _onEnded = onEnded;
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Token = _cancellation.Token;
        }

        public Guid? UserId { get; }
        public CancellationToken Token { get; }
        public bool IsStopRequested { get; private set; }
        public long ElapsedMs => _stopwatch.ElapsedMilliseconds;

        public string Start(string kind, string title, string? detail, string? id = null)
        {
            var step = new AiChatStep(id ?? Guid.NewGuid().ToString("N"), kind, Limit(title) ?? string.Empty, Limit(detail), AiChatStepStatuses.Running);
            Add(step);
            return step.Id;
        }

        public void AddNote(string text)
        {
            if (Limit(text) is { } note)
                Add(new AiChatStep(Guid.NewGuid().ToString("N"), AiChatStepKinds.Note, string.Empty, note, AiChatStepStatuses.Done));
        }

        public void Finish(string id, bool isSuccess, string? result = null, string? detail = null)
        {
            lock (_sync)
            {
                var index = _steps.FindIndex(step => step.Id == id);
                if (index < 0 || _steps[index].Status != AiChatStepStatuses.Running)
                    return;

                _steps[index] = _steps[index] with
                {
                    Status = isSuccess ? AiChatStepStatuses.Done : AiChatStepStatuses.Failed,
                    Result = Limit(result),
                    Detail = Limit(detail) ?? _steps[index].Detail,
                    DurationMs = ElapsedMs - _startedAt[id]
                };
                _onStep(_steps[index]);
            }
        }

        public List<AiChatStep> Close()
        {
            lock (_sync)
            {
                for (var index = 0; index < _steps.Count; index++)
                {
                    if (_steps[index].Status != AiChatStepStatuses.Running)
                        continue;

                    _steps[index] = _steps[index] with
                    {
                        Status = IsStopRequested ? AiChatStepStatuses.Stopped : AiChatStepStatuses.Done,
                        DurationMs = ElapsedMs - _startedAt[_steps[index].Id]
                    };
                    _onStep(_steps[index]);
                }

                return [.. _steps];
            }
        }

        public List<AiChatStep> Snapshot()
        {
            lock (_sync)
                return [.. _steps];
        }

        public bool TryStop()
        {
            lock (_sync)
            {
                if (_isEnded)
                    return false;
                IsStopRequested = true;
            }

            // Kilit dışında: iptali bekleyen kod bu çağrının içinde çalışıp adım yazabilir
            try
            {
                _cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Cevap tam bu sırada bitti
            }
            return true;
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_isEnded)
                    return;
                _isEnded = true;
            }

            _onEnded(this);
            _cancellation.Dispose();
        }

        private void Add(AiChatStep step)
        {
            lock (_sync)
            {
                var index = _steps.FindIndex(existing => existing.Id == step.Id);
                if (index < 0 && _steps.Count < MaxSteps)
                {
                    _startedAt[step.Id] = ElapsedMs;
                    _steps.Add(step);
                }
                else if (index >= 0 && _steps[index].Status == AiChatStepStatuses.Running)
                {
                    _steps[index] = step = step with { Detail = step.Detail ?? _steps[index].Detail };
                }
                else
                {
                    return;
                }

                _onStep(step);
            }
        }

        private static string? Limit(string? text)
        {
            var line = string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (line.Length == 0)
                return null;

            return line.Length <= MaxTextLength ? line : line[..(MaxTextLength - 1)].TrimEnd() + "…";
        }
    }
}
