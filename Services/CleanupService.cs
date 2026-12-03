
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using DiskCleaner.Models;
using System.Linq;

namespace DiskCleaner.Services;

public class CleanupService
{
	private readonly int MinimumAgeDays;

	private readonly string allowedRoot;

	public CleanupService(
		CleanupTargetType targetType =
			CleanupTargetType.UserTemp)
	{
		var policy = CleanupPolicyProvider
			.GetPolicies()
			.First(p => p.Type == targetType);

		allowedRoot = policy.RootPath;

		MinimumAgeDays = policy.MinimumAgeDays;
	}

    public Task<List<CleanupCandidate>> PreviewAsync()
    {
        return Task.Run(() => BuildPreview());
    }

    public Task<CleanupResult> CleanAsync(
        IReadOnlyList<CleanupCandidate> candidates)
    {
        return Task.Run(() => CleanFiles(candidates));
    }

    private bool IsInsideAllowedRoot(string path)
    {
        string fullPath = Path.GetFullPath(path);

        string root = allowedRoot.TrimEnd(
            Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        return fullPath.StartsWith(
            root,
            StringComparison.OrdinalIgnoreCase);
    }

    private bool HasSafePath(string path)
    {
        string? current = Path.GetFullPath(path);

        while (current != null)
        {
            var attributes = File.GetAttributes(current);

            if ((attributes &
                FileAttributes.ReparsePoint) != 0)
            {
                return false;
            }

            current = Path.GetDirectoryName(current);
        }

        return true;
    }

    private bool IsRootAvailable()
    {
        if (!string.Equals(
            Path.GetPathRoot(allowedRoot),
            @"C:\",
            StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Directory.Exists(allowedRoot)
            && HasSafePath(allowedRoot);
    }

    private List<CleanupCandidate> BuildPreview()
    {
        var candidates = new List<CleanupCandidate>();

        if (!IsRootAvailable())
            return candidates;

        var pending = new Stack<string>();

        pending.Push(allowedRoot);

        DateTime cutoff =
            DateTime.UtcNow.AddDays(-MinimumAgeDays);

        while (pending.Count > 0)
        {
            string current = pending.Pop();

            try
            {
                if (!HasSafePath(current))
                    continue;

                foreach (string entry in
                    Directory.EnumerateFileSystemEntries(current))
                {
                    try
                    {
                        var attributes =
                            File.GetAttributes(entry);

                        if ((attributes &
                            FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }

                        if ((attributes &
                            FileAttributes.Directory) != 0)
                        {
                            pending.Push(entry);
                            continue;
                        }

                        if (!IsInsideAllowedRoot(entry))
                            continue;

                        if ((attributes &
                            (FileAttributes.ReadOnly |
                             FileAttributes.System |
                             FileAttributes.Hidden)) != 0)
                        {
                            continue;
                        }

                        var file = new FileInfo(entry);

                        if (file.LastWriteTimeUtc > cutoff)
                            continue;

                        candidates.Add(new CleanupCandidate
                        {
                            FullPath = file.FullName,
                            SizeBytes = file.Length,
                            LastWriteTimeUtc =
                                file.LastWriteTimeUtc
                        });
                    }
                    catch (UnauthorizedAccessException)
                    {
                        continue;
                    }
                    catch (IOException)
                    {
                        continue;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            catch (IOException)
            {
                continue;
            }
        }

        return candidates;
    }

    private CleanupResult CleanFiles(
        IReadOnlyList<CleanupCandidate> candidates)
    {
        var result = new CleanupResult();

        if (!IsRootAvailable())
        {
            result.SkippedFiles = candidates.Count;
            return result;
        }

        DateTime cutoff =
            DateTime.UtcNow.AddDays(-MinimumAgeDays);

        foreach (var candidate in candidates)
        {
            try
            {
                string path = candidate.FullPath;

                if (!IsInsideAllowedRoot(path)
                    || !File.Exists(path)
                    || !HasSafePath(path))
                {
                    result.SkippedFiles++;
                    continue;
                }

                var attributes = File.GetAttributes(path);

                if ((attributes &
                    (FileAttributes.Directory |
                     FileAttributes.ReparsePoint |
                     FileAttributes.ReadOnly |
                     FileAttributes.System |
                     FileAttributes.Hidden)) != 0)
                {
                    result.SkippedFiles++;
                    continue;
                }

                var file = new FileInfo(path);

                if (file.LastWriteTimeUtc > cutoff
                    || file.LastWriteTimeUtc
                        != candidate.LastWriteTimeUtc
                    || file.Length != candidate.SizeBytes)
                {
                    result.SkippedFiles++;
                    continue;
                }

                long size = file.Length;

                File.Delete(path);

                if (!File.Exists(path))
                {
                    result.DeletedFiles++;
                    result.DeletedBytes += size;
                }
                else
                {
                    result.FailedFiles++;
                }
            }
            catch (UnauthorizedAccessException)
            {
                result.SkippedFiles++;
            }
            catch (IOException)
            {
                result.SkippedFiles++;
            }
            catch (Exception)
            {
                result.FailedFiles++;
            }
        }

        return result;
    }
}
