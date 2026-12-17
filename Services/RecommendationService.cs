using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
namespace DiskCleaner.Services;
public sealed record Recommendation(string Path, long Bytes, DateTime Access, DateTime Modified, string Advice, bool CanDelete, bool IsDriver = false, string Category = "驱动包");
public sealed class RecommendationReport
{
    public List<Recommendation> Items {get;} = new();
    public int Skipped {get;set;}
    public int ScannedFiles {get;set;}
    public List<string> RootStatus {get;} = new();
}
public sealed class RecommendationService
{
    private static readonly HashSet<string> Archives = new(StringComparer.OrdinalIgnoreCase) { ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".iso", ".cab" };
    private static readonly HashSet<string> Installers = new(StringComparer.OrdinalIgnoreCase) { ".msi", ".msp", ".msu", ".exe", ".appx", ".msix", ".appxbundle", ".msixbundle" };
    private static readonly HashSet<string> Logs = new(StringComparer.OrdinalIgnoreCase) { ".log", ".etl", ".evtx", ".dmp", ".mdmp", ".hdmp", ".wer" };
    private static readonly HashSet<string> PersonalFiles = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".avi", ".mov", ".jpg", ".jpeg", ".png", ".pdf", ".mp3", ".wav", ".docx", ".xlsx", ".pptx", ".txt" };
    // Hard deny list takes precedence over every location and age rule.
    private static readonly HashSet<string> ProtectedExtensions = new(StringComparer.OrdinalIgnoreCase) { ".dll", ".sys", ".so", ".dylib", ".drv", ".ocx", ".mui", ".cpl", ".efi", ".cat", ".inf", ".exe", ".com", ".scr", ".bat", ".cmd", ".ps1", ".vhd", ".vhdx", ".vmdk", ".db", ".sqlite", ".sqlite3", ".dat", ".reg", ".ini", ".cfg", ".config", ".lnk", ".pyd", ".node", ".jar", ".class", ".lib", ".a", ".ko" };
    private static bool IsProtectedBinary(string path) => ProtectedExtensions.Contains(Path.GetExtension(path)) || Path.GetFileName(path).Contains(".so.", StringComparison.OrdinalIgnoreCase);
    private const long MiB = 1048576;
    private static bool Under(string path,string root) => !string.IsNullOrWhiteSpace(root) && Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    private static bool AtOrUnder(string path,string root) => Under(path,root)||string.Equals(path,root,StringComparison.OrdinalIgnoreCase);
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static string Downloads => Path.Combine(Home,"Downloads");
    private static string[] Personal => new[]{Downloads,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)};
    private static bool Protected(string path) => new[]{@"C:\Windows",@"C:\System Volume Information",@"C:\$Recycle.Bin",@"C:\Recovery",@"C:\$WinREAgent",@"C:\$WINDOWS.~BT",@"C:\Windows.old",@"C:\Boot",@"C:\EFI",@"C:\Program Files",@"C:\Program Files (x86)",@"C:\ProgramData"}.Any(r=>AtOrUnder(path,r));
    private static bool Safe(string path) { for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p)) if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false; return true; }
    private static bool HasPart(string path,params string[] parts) => path.Split('\\').Any(p=>parts.Contains(p,StringComparer.OrdinalIgnoreCase));
    private const FileAttributes Blocked = FileAttributes.Directory|FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.ReparsePoint|FileAttributes.Offline;
    private static bool Old(FileInfo f,int days) => f.LastAccessTimeUtc<=DateTime.UtcNow.AddDays(-days)&&f.LastWriteTimeUtc<=DateTime.UtcNow.AddDays(-days);
    private static string Category(string path) {
        string ext=Path.GetExtension(path);
        if(Under(path,@"C:\ProgramData\Adobe\ARM") && Installers.Contains(ext))return "软件更新包";
        if(Under(path,@"C:\Windows\SoftwareDistribution\Download") || ext.Equals(".msu",StringComparison.OrdinalIgnoreCase) || ext.Equals(".msp",StringComparison.OrdinalIgnoreCase))return "软件/系统更新包";
        if(Logs.Contains(ext)||ext.Equals(".xlog",StringComparison.OrdinalIgnoreCase))return Under(path,@"C:\Windows")?"系统日志/转储":"软件日志/转储";
        if(Archives.Contains(ext))return "压缩包/镜像";
        if(Installers.Contains(ext))return "安装包/程序";
        if(ext.Equals(".tmp",StringComparison.OrdinalIgnoreCase)||Under(path,Path.Combine(Local,"Temp")))return "临时文件";
        return "其他大文件";
    }
    private static bool Eligible(FileInfo f) {
        string path=f.FullName, ext=f.Extension;
        if(IsProtectedBinary(path) || !Under(path,@"C:\") || Protected(path) || (f.Attributes&Blocked)!=0)return false;
        if(Under(path,Path.Combine(Local,"CrashDumps")))return Logs.Contains(ext)&&Old(f,30);
        if(Under(path,Path.Combine(Local,"Temp")))return (Archives.Contains(ext)||Logs.Contains(ext)||ext.Equals(".tmp",StringComparison.OrdinalIgnoreCase))&&Old(f,30);
        return Under(path,Home)&&Personal.Any(r=>Under(path,r))&&!HasPart(path,"AppData",".git","node_modules",".venv","bin","obj","Packages","Database","Data","Cache","Logs","Windows")&&Old(f,90)&& (Archives.Contains(ext)||PersonalFiles.Contains(ext)||(Under(path,Downloads)&&Installers.Contains(ext)));
    }
    public Task<RecommendationReport> ScanAsync()=>Task.Run(()=>{
        var report=new RecommendationReport(); var stack=new Stack<string>(); stack.Push(@"C:\");
        int dirs=0, protectedCount=0;
        while(stack.Count>0){var dir=stack.Pop();try{
            if(!Safe(dir)){report.Skipped++;continue;} dirs++;
            foreach(var path in Directory.EnumerateFileSystemEntries(dir)){try{
                var a=File.GetAttributes(path); if((a&FileAttributes.ReparsePoint)!=0){report.Skipped++;continue;}
                if((a&FileAttributes.Directory)!=0){stack.Push(path);continue;}
                report.ScannedFiles++; var f=new FileInfo(path); long bytes=f.Length; string category=Category(path);
                if(IsProtectedBinary(path) || Under(path,@"C:\Windows\System32\DriverStore") || Under(path,@"C:\Windows\Installer") || Under(path,@"C:\Windows\WinSxS"))continue;
                if(category=="其他大文件" && (Protected(path)||!PersonalFiles.Contains(f.Extension)))continue;
                long threshold=category=="其他大文件"?100*MiB:MiB;
                if(bytes<threshold)continue;
                bool can=Eligible(f); if(!can)protectedCount++;
                string advice=can?"可永久删除候选：确认用途及备份":Protected(path)?"系统/应用目录：仅诊断，使用专用维护方式":"用途或时间未满足安全规则：仅诊断";
                if(Under(path,@"C:\ProgramData\Adobe\ARM"))advice="Adobe 更新缓存：待核实，不直接删除";
                if(Under(path,@"C:\Windows\System32\DriverStore"))advice="驱动组件：保护，不直接删除";
                report.Items.Add(new(f.FullName,bytes,f.LastAccessTime,f.LastWriteTime,advice,can,false,category));
            }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){report.Skipped++;}}
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){report.Skipped++;}}
        ScanDrivers(report); report.Items.Sort((a,b)=>b.Bytes.CompareTo(a.Bytes));
        report.RootStatus.Add($"全 C 盘：遍历 {dirs} 个目录；{protectedCount} 个文件仅诊断。分类文件 >=1 MB，其他文件 >=100 MB；不跟随重解析点；无权限项跳过；驱动包与内部文件可能重复统计。");return report;});
    // Read-only driver inventory. Never remove a driver from this module.
    private static void ScanDrivers(RecommendationReport report)
    {
        try
        {
            using var process = new System.Diagnostics.Process();
            var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe") { UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true };
            psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-NonInteractive"); psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add("$ErrorActionPreference='Stop'; $active=@(Get-CimInstance Win32_PnPSignedDriver | ForEach-Object InfName); $drivers=@(Get-WindowsDriver -Online | Where-Object { $_.ProviderName -eq 'NVIDIA' -and $_.OriginalFileName -like '*nvhm.inf' } | Sort-Object Date -Descending); foreach($d in $drivers){ [pscustomobject]@{Inf=$d.Driver;Path=$d.OriginalFileName;Date=$d.Date.ToString('yyyy-MM-dd');Version=$d.Version.ToString();Active=($active -contains $d.Driver)} | ConvertTo-Json -Compress }");
            process.StartInfo=psi; process.Start();
            var output=process.StandardOutput.ReadToEndAsync(); var error=process.StandardError.ReadToEndAsync();
            if(!process.WaitForExit(120000)){process.Kill(true);report.RootStatus.Add("驱动查询超时。");return;}
            if(process.ExitCode!=0){report.RootStatus.Add("驱动查询失败：请以管理员身份运行。"+error.GetAwaiter().GetResult());return;}
            bool spare=false;
            foreach(var line in output.GetAwaiter().GetResult().Split('\n',StringSplitOptions.RemoveEmptyEntries))
            {
                using var doc=System.Text.Json.JsonDocument.Parse(line.Trim()); var j=doc.RootElement;
                string inf=j.GetProperty("Inf").GetString()!, path=j.GetProperty("Path").GetString()!;
                string dir=Path.GetDirectoryName(path)!;
                if(!Under(dir,@"C:\Windows\System32\DriverStore\FileRepository")||!Safe(dir))continue;
                long bytes=0; var dirs=new Stack<string>();dirs.Push(dir);
                while(dirs.Count>0){foreach(var entry in Directory.EnumerateFileSystemEntries(dirs.Pop())){var a=File.GetAttributes(entry);if((a&FileAttributes.ReparsePoint)!=0)continue;if((a&FileAttributes.Directory)!=0)dirs.Push(entry);else bytes+=new FileInfo(entry).Length;}}
                bool active=j.GetProperty("Active").GetBoolean(); bool reserve=!active&&!spare; if(reserve)spare=true;
                string advice=inf+" / "+j.GetProperty("Version").GetString()+"："+(active?"设备使用中，保护":reserve?"保留一个历史版本供回滚":"历史驱动候选，需核实设备依赖；仅调查");
                var date=DateTime.ParseExact(j.GetProperty("Date").GetString()!,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                report.Items.Add(new(dir,bytes,DateTime.MinValue,date,advice,false,true));
            }
            report.RootStatus.Add("NVIDIA nvhm.inf 驱动专项：只查询，不执行删除；日期为驱动发布日期。");
        }
        catch(Exception ex){report.RootStatus.Add("驱动专项未完成："+ex.Message);}
    }
    public static void DeletePermanent(Recommendation item) {
        string p=Path.GetFullPath(item.Path);
        if(IsProtectedBinary(p)||item.IsDriver||!item.CanDelete||!Safe(p))throw new IOException("路径不符合删除规则");
        var f=new FileInfo(p);
        if(!f.Exists||f.Length!=item.Bytes||f.LastWriteTime!=item.Modified||!Eligible(f))throw new IOException("文件已变化、近期使用或受保护");
        // Recheck ancestors immediately before removal. This does not eliminate all filesystem races.
        if(IsProtectedBinary(p)||!Safe(p)||!Eligible(new FileInfo(p)))throw new IOException("路径或文件状态已变化");
        File.Delete(p);
        if(File.Exists(p))throw new IOException("文件仍存在");
    }
}
