
using System.IO;
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public class DiskService
{
    public DiskStatus GetDiskStatus(string driveName = "C:")
    {
        DriveInfo drive = new DriveInfo(driveName);

        return new DiskStatus
        {
            DriveName = drive.Name,
            TotalBytes = drive.TotalSize,
            FreeBytes = drive.TotalFreeSpace
        };
    }
}
