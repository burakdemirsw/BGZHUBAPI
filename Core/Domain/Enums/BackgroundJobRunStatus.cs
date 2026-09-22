namespace Domain.Enums;

/// <summary>BackgroundJobs.LastRunStatus.</summary>
public enum BackgroundJobRunStatus : byte
{
    Running = 1,
    Success = 2,
    Error = 3
}
