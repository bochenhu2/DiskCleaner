
namespace DiskCleaner.Models;

public class ScanTarget
{
    public string Category { get; init; } = string.Empty;

    public string DirectoryPath { get; init; } = string.Empty;

    public bool AnalysisOnly { get; init; } = true;
}
