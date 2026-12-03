
using System.Collections.Generic;

namespace DiskCleaner.Models;

public class DiskAnalysisResult
{
    public List<DirectoryUsage> Directories { get; set; }
        = new();

    public List<LargeFileInfo> LargeFiles { get; set; }
        = new();

    public long TotalScannedBytes { get; set; }

    public long TotalFiles { get; set; }

    public long SkippedCount { get; set; }

    public double ElapsedSeconds { get; set; }

    public double TotalScannedGB =>
        TotalScannedBytes / 1073741824.0;
}
