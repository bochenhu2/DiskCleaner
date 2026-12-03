
namespace DiskCleaner.Models;

public class CleanupCandidate
{
    public string FullPath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public DateTime LastWriteTimeUtc { get; init; }
}

public class CleanupResult
{
    public long DeletedFiles { get; set; }

    public long DeletedBytes { get; set; }

    public long SkippedFiles { get; set; }

    public long FailedFiles { get; set; }

    public double DeletedMB =>
        DeletedBytes / 1048576.0;

    public double DeletedGB =>
        DeletedBytes / 1073741824.0;
}
