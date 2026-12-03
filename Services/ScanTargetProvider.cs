
using System;
using System.IO;
using System.Collections.Generic;
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public class ScanTargetProvider
{
    public List<ScanTarget> GetTargets()
    {
        var targets = new List<ScanTarget>();

        string local = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);

        string windows = Environment.GetFolderPath(
            Environment.SpecialFolder.Windows);

        string programData = Environment.GetFolderPath(
            Environment.SpecialFolder.CommonApplicationData);

        AddTarget(targets, "用户临时文件",
            Path.Combine(local, "Temp"));

        AddTarget(targets, "系统临时文件",
            Path.Combine(windows, "Temp"));

        AddTarget(targets, "系统错误报告",
            Path.Combine(programData,
                "Microsoft", "Windows", "WER", "ReportArchive"));

        AddTarget(targets, "DirectX 缓存",
            Path.Combine(local, "D3DSCache"));

        AddTarget(targets, "NVIDIA DX 缓存",
            Path.Combine(local, "NVIDIA", "DXCache"));

        AddTarget(targets, "NVIDIA GL 缓存",
            Path.Combine(local, "NVIDIA", "GLCache"));

        AddTarget(targets, "AMD DX 缓存",
            Path.Combine(local, "AMD", "DxCache"));

        AddTarget(targets, "AMD GL 缓存",
            Path.Combine(local, "AMD", "GLCache"));

        AddTarget(targets, "Windows 更新下载缓存",
            Path.Combine(windows,
                "SoftwareDistribution", "Download"));

        AddBrowserTargets(
            targets,
            "Chrome",
            Path.Combine(local,
                "Google", "Chrome", "User Data"));

        AddBrowserTargets(
            targets,
            "Edge",
            Path.Combine(local,
                "Microsoft", "Edge", "User Data"));

        return targets;
    }

    private void AddTarget(
        List<ScanTarget> targets,
        string category,
        string path)
    {
        if (!Directory.Exists(path))
            return;

        targets.Add(new ScanTarget
        {
            Category = category,
            DirectoryPath = path,
            AnalysisOnly = true
        });
    }

    private void AddBrowserTargets(
        List<ScanTarget> targets,
        string browser,
        string userDataPath)
    {
        if (!Directory.Exists(userDataPath))
            return;

        try
        {
            foreach (string profilePath in
                Directory.EnumerateDirectories(userDataPath))
            {
                if ((File.GetAttributes(profilePath) &
                    FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }

                string profileName =
                    Path.GetFileName(profilePath);

                if (profileName != "Default" &&
                    !profileName.StartsWith(
                        "Profile ",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                AddTarget(
                    targets,
                    $"{browser} 缓存",
                    Path.Combine(profilePath, "Cache"));

                AddTarget(
                    targets,
                    $"{browser} 代码缓存",
                    Path.Combine(profilePath, "Code Cache"));

                AddTarget(
                    targets,
                    $"{browser} GPU 缓存",
                    Path.Combine(profilePath, "GPUCache"));
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Skip inaccessible browser directories.
        }
        catch (IOException)
        {
            // Skip unavailable browser directories.
        }
    }
}
