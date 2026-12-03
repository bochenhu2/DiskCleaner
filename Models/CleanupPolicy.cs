
namespace DiskCleaner.Models;

public enum CleanupTargetType
{
    UserTemp,
    DirectXCache,
    NvidiaDXCache,
    NvidiaGLCache,
    IntelShaderCache,
    ChromeCache,
    ChromeCodeCache,
    ChromeGPUCache,
    EdgeCache,
    EdgeCodeCache,
    EdgeGPUCache
}

public class CleanupPolicy
{
    public CleanupTargetType Type { get; init; }

    public string Name { get; init; } = string.Empty;

    public string RootPath { get; init; } = string.Empty;

    public int MinimumAgeDays { get; init; } = 7;
}
