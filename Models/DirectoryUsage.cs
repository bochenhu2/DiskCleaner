
namespace DiskCleaner.Models;

public class DirectoryUsage
{
    public string Name { get; init; } = string.Empty;

    public string FullPath { get; init; } = string.Empty;

    public long TotalBytes { get; set; }

    public long FileCount { get; set; }

    public long SkippedCount { get; set; }

    public double TotalGB =>
        TotalBytes / 1073741824.0;
}

public class LargeFileInfo
{
    public string FullPath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public double SizeGB =>
        SizeBytes / 1073741824.0;
}
