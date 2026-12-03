
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public class DiskAnalysisService
{
    private const int TopFileCount = 50;

    public Task<DiskAnalysisResult> AnalyzeAsync(
        IProgress<string>? progress = null,
        CancellationToken token = default)
    {
        return Task.Run(
            () => AnalyzeDisk(progress, token),
            token);
    }

    private DiskAnalysisResult AnalyzeDisk(
        IProgress<string>? progress,
        CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();

        var result = new DiskAnalysisResult();

        var topFiles =
            new PriorityQueue<LargeFileInfo, long>();

        var rootFiles = new DirectoryUsage
        {
            Name = "根目录文件",
            FullPath = @"C:\"
        };

        foreach (string entry in
            Directory.EnumerateFileSystemEntries(@"C:\"))
        {
            token.ThrowIfCancellationRequested();

            try
            {
                var attributes = File.GetAttributes(entry);

                if ((attributes &
                    FileAttributes.ReparsePoint) != 0)
                {
                    result.SkippedCount++;
                    continue;
                }

                if ((attributes &
                    FileAttributes.Directory) != 0)
                {
                    var usage = new DirectoryUsage
                    {
                        Name = Path.GetFileName(entry),
                        FullPath = entry
                    };

                    progress?.Report(
                        $"正在分析：{usage.FullPath}");

                    AnalyzeDirectory(
                        usage, topFiles, progress, token);

                    result.Directories.Add(usage);
                }
                else
                {
                    AddFile(entry, rootFiles, topFiles);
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

        result.Directories.Add(rootFiles);

        result.Directories = result.Directories
            .OrderByDescending(x => x.TotalBytes)
            .ToList();

        result.LargeFiles = topFiles.UnorderedItems
            .Select(x => x.Element)
            .OrderByDescending(x => x.SizeBytes)
            .ToList();

        result.TotalScannedBytes =
            result.Directories.Sum(x => x.TotalBytes);

        result.TotalFiles =
            result.Directories.Sum(x => x.FileCount);

        result.SkippedCount +=
            result.Directories.Sum(x => x.SkippedCount);

        stopwatch.Stop();

        result.ElapsedSeconds =
            stopwatch.Elapsed.TotalSeconds;

        return result;
    }

    private void AnalyzeDirectory(
        DirectoryUsage usage,
        PriorityQueue<LargeFileInfo, long> topFiles,
        IProgress<string>? progress,
        CancellationToken token)
    {
        var pending = new Stack<string>();

        pending.Push(usage.FullPath);

        var timer = Stopwatch.StartNew();

        while (pending.Count > 0)
        {
            token.ThrowIfCancellationRequested();

            string current = pending.Pop();

            if (timer.ElapsedMilliseconds >= 500)
            {
                progress?.Report($"正在分析：{current}");
                timer.Restart();
            }

            try
            {
                if ((File.GetAttributes(current) &
                    FileAttributes.ReparsePoint) != 0)
                {
                    usage.SkippedCount++;
                    continue;
                }

                foreach (string entry in
                    Directory.EnumerateFileSystemEntries(current))
                {
                    token.ThrowIfCancellationRequested();

                    try
                    {
                        var attributes =
                            File.GetAttributes(entry);

                        if ((attributes &
                            FileAttributes.ReparsePoint) != 0)
                        {
                            usage.SkippedCount++;
                            continue;
                        }

                        if ((attributes &
                            FileAttributes.Directory) != 0)
                        {
                            pending.Push(entry);
                        }
                        else
                        {
                            AddFile(entry, usage, topFiles);
                        }
                    }
                    catch (UnauthorizedAccessException)
                    {
                        usage.SkippedCount++;
                    }
                    catch (IOException)
                    {
                        usage.SkippedCount++;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                usage.SkippedCount++;
            }
            catch (IOException)
            {
                usage.SkippedCount++;
            }
        }
    }

    private void AddFile(
        string path,
        DirectoryUsage usage,
        PriorityQueue<LargeFileInfo, long> topFiles)
    {
        var file = new FileInfo(path);

        long size = file.Length;

        usage.TotalBytes += size;
        usage.FileCount++;

        if (topFiles.Count >= TopFileCount)
        {
            if (topFiles.TryPeek(out _, out long minSize)
                && size <= minSize)
            {
                return;
            }
        }

        topFiles.Enqueue(
            new LargeFileInfo
            {
                FullPath = path,
                SizeBytes = size
            },
            size);

        if (topFiles.Count > TopFileCount)
        {
            topFiles.Dequeue();
        }
    }
}
