
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public class ScanService
{
    private const int MinimumAgeDays = 7;

    public Task<List<ScanResult>> ScanAsync()
    {
        return Task.Run(() =>
        {
            var targets = new (string Category, string Path)[]
            {
                (
                    "用户临时文件",
                    Path.Combine(
                        Environment.GetFolderPath(
                            Environment.SpecialFolder.LocalApplicationData),
                        "Temp")
                ),
                (
                    "系统临时文件",
                    Path.Combine(
                        Environment.GetFolderPath(
                            Environment.SpecialFolder.Windows),
                        "Temp")
                ),
                (
                    "系统错误报告",
                    Path.Combine(
                        Environment.GetFolderPath(
                            Environment.SpecialFolder.CommonApplicationData),
                        "Microsoft", "Windows", "WER", "ReportArchive")
                )
            };

            var results = new List<ScanResult>();

            foreach (var target in targets)
            {
                results.Add(
                    ScanDirectory(target.Category, target.Path)
                );
            }

            return results;
        });
    }

    private ScanResult ScanDirectory(
        string category, string path)
    {
        var result = new ScanResult
        {
            Category = category,
            DirectoryPath = path
        };

        DateTime cutoff =
            DateTime.UtcNow.AddDays(-MinimumAgeDays);

        try
        {
            path = Path.GetFullPath(path);

            if (!string.Equals(
                Path.GetPathRoot(path),
                @"C:\",
                StringComparison.OrdinalIgnoreCase))
            {
                result.SkippedCount++;
                return result;
            }

            // Check the root and all parent directories.
            DirectoryInfo? parent = new DirectoryInfo(path);

            while (parent != null)
            {
                if ((parent.Attributes &
                    FileAttributes.ReparsePoint) != 0)
                {
                    result.SkippedCount++;
                    return result;
                }

                parent = parent.Parent;
            }

            var pending = new Stack<string>();
            pending.Push(path);

            while (pending.Count > 0)
            {
                string current = pending.Pop();

                try
                {
                    if ((File.GetAttributes(current) &
                        FileAttributes.ReparsePoint) != 0)
                    {
                        result.SkippedCount++;
                        continue;
                    }

                    foreach (string entry in
                        Directory.EnumerateFileSystemEntries(current))
                    {
                        try
                        {
                            FileAttributes attributes =
                                File.GetAttributes(entry);

                            if ((attributes &
                                FileAttributes.ReparsePoint) != 0)
                            {
                                result.SkippedCount++;
                                continue;
                            }

                            if ((attributes &
                                FileAttributes.Directory) != 0)
                            {
                                pending.Push(entry);
                                continue;
                            }

                            var file = new FileInfo(entry);

                            if (file.LastWriteTimeUtc > cutoff ||
                                file.CreationTimeUtc > cutoff)
                            {
                                continue;
                            }

                            result.TotalBytes += file.Length;
                            result.FileCount++;
                        }
                        catch (UnauthorizedAccessException)
                        {
                            result.SkippedCount++;
                        }
                        catch (IOException)
                        {
                            result.SkippedCount++;
                        }
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    result.SkippedCount++;
                }
                catch (IOException)
                {
                    result.SkippedCount++;
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            result.SkippedCount++;
        }
        catch (IOException)
        {
            result.SkippedCount++;
        }

        return result;
    }
}
