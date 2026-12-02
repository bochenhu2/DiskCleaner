
namespace DiskCleaner.Models;

public class DiskStatus
{
    public string DriveName { get; init; } = string.Empty;

    public long TotalBytes { get; init; }

    public long FreeBytes { get; init; }

    public long UsedBytes => TotalBytes - FreeBytes;

    public double UsagePercent =>
        TotalBytes > 0
            ? (double)UsedBytes / TotalBytes * 100
            : 0;

    public double TotalGB => TotalBytes / 1073741824.0;

    public double FreeGB => FreeBytes / 1073741824.0;

    public double UsedGB => UsedBytes / 1073741824.0;
}
