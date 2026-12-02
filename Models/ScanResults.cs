namespace DiskCleaner.Models;

public class ScanResult
{
    public string Category { get; init; } = string.Empty;

    public string DirectoryPath { get; init; } = string.Empty;

    public long FileCount { get; set; }

    public long TotalBytes { get; set; }

    public long SkippedCount { get; set; }

    public double TotalMB => TotalBytes / 1048576.0;

    public double TotalGB => TotalBytes / 1073741824.0;
}
