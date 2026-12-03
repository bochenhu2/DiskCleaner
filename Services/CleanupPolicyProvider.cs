
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public static class CleanupPolicyProvider
{
    public static List<CleanupPolicy> GetPolicies()
    {
        string local = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        string localLow = Path.GetFullPath(
            Path.Combine(local, "..", "LocalLow"));

        var policies = new List<CleanupPolicy>();

        void Add(
            CleanupTargetType type,
            string name,
            string path)
        {
            policies.Add(new CleanupPolicy
            {
                Type = type,
                Name = name,
                RootPath = Path.GetFullPath(path),
                MinimumAgeDays = 7
            });
        }

        Add(
            CleanupTargetType.UserTemp,
            "用户临时文件",
            Path.Combine(local, "Temp"));

        Add(
            CleanupTargetType.DirectXCache,
            "DirectX 缓存",
            Path.Combine(local, "D3DSCache"));

        Add(
            CleanupTargetType.NvidiaDXCache,
            "NVIDIA DirectX 缓存",
            Path.Combine(local, "NVIDIA", "DXCache"));

        Add(
            CleanupTargetType.NvidiaGLCache,
            "NVIDIA OpenGL 缓存",
            Path.Combine(local, "NVIDIA", "GLCache"));

        Add(
            CleanupTargetType.IntelShaderCache,
            "Intel Shader 缓存",
            Path.Combine(localLow, "Intel", "ShaderCache"));

        string chrome = Path.Combine(
            local, "Google", "Chrome",
            "User Data", "Default");

        Add(
            CleanupTargetType.ChromeCache,
            "Chrome 缓存",
            Path.Combine(chrome, "Cache"));

        Add(
            CleanupTargetType.ChromeCodeCache,
            "Chrome 代码缓存",
            Path.Combine(chrome, "Code Cache"));

        Add(
            CleanupTargetType.ChromeGPUCache,
            "Chrome GPU 缓存",
            Path.Combine(chrome, "GPUCache"));

        string edge = Path.Combine(
            local, "Microsoft", "Edge",
            "User Data", "Default");

        Add(
            CleanupTargetType.EdgeCache,
            "Edge 缓存",
            Path.Combine(edge, "Cache"));

        Add(
            CleanupTargetType.EdgeCodeCache,
            "Edge 代码缓存",
            Path.Combine(edge, "Code Cache"));

        Add(
            CleanupTargetType.EdgeGPUCache,
            "Edge GPU 缓存",
            Path.Combine(edge, "GPUCache"));

        return policies;
    }
}
