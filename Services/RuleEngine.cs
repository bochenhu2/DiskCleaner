using System.IO.Enumeration;
using System.Text.Json;
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public sealed class RuleEngine
{
    public string Root {get;}=@"C:\";
    public string WindowsRoot {get;}=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    public string Local {get;}=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public string Home {get;}=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public string ProgramData {get;}=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    public List<Rule> Rules {get;}
    public List<string> Warnings {get;}=new();
    private readonly List<Rule> builtins=new();
    public static bool Under(string p,string root)=>!string.IsNullOrWhiteSpace(root)&&p.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
    public static bool AtOrUnder(string p,string root)=>Under(p,root)||string.Equals(p.TrimEnd('\\'),root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
    private static HashSet<string> Set(string s)=>new(s.Split(' '),StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Deny=Set(".dll .so .sys .drv .ocx .efi .mui .cpl .cat .inf .exe .com .scr .bat .cmd .ps1 .pyd .node .jar .class .lib .a .ko .db .sqlite .sqlite3 .dat .reg .ini .cfg .config .lnk .vhd .vhdx .vmdk .evtx .key .pem .pfx .kdbx .cab");
    private static readonly HashSet<string> Archives=Set(".zip .rar .7z .iso .tar .gz .tgz .xz .bz2");
    private static readonly HashSet<string> Installers=Set(".msi .msp .msu .exe .cab .appx .msix");
    private static readonly HashSet<string> Logs=Set(".log .etl .evtx .dmp .mdmp .wer .xlog");
    private static readonly HashSet<string> Media=Set(".mp4 .mkv .avi .mov .mp3 .wav .jpg .jpeg .png .pdf .docx .xlsx .pptx");
    private static readonly HashSet<string> TempTypes=Set(".tmp .log .etl .dmp .mdmp .wer");
    private const FileAttributes Block=FileAttributes.Directory|FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.Offline|FileAttributes.Encrypted|FileAttributes.Hidden;
    public RuleEngine(string? config=null)
    {
        void Add(string id,string name,string root,string pattern,string ext,int age=7)
        {if(Under(root,Root))builtins.Add(new(id,name,root,pattern,ext,age,0));}
        Add("windows-update-etl","Windows Update 历史 ETL",Path.Combine(WindowsRoot,"Temp"),"WindowsUpdate*.etl",".etl");
        Add("user-temp","用户旧临时文件",Path.Combine(Local,"Temp"),"*","",30);
        Add("user-crash","用户崩溃转储",Path.Combine(Local,"CrashDumps"),"*.dmp",".dmp",30);
        Add("wer-archive","Windows 错误报告",Path.Combine(ProgramData,"Microsoft","Windows","WER","ReportArchive"),"*.wer",".wer",30);
        foreach(var (id,relative) in new[]{("directx","D3DSCache"),("nvidia-dx",@"NVIDIA\DXCache"),("nvidia-gl",@"NVIDIA\GLCache"),("amd-dx",@"AMD\DxCache"),("amd-gl",@"AMD\GLCache")})
            Add(id,"显卡缓存 "+id,Path.Combine(Local,relative),"*","",7);
        if(!string.IsNullOrEmpty(Local))Add("intel","Intel Shader 缓存",Path.Combine(Path.GetDirectoryName(Local)!,"LocalLow","Intel","ShaderCache"),"*","",7);
        foreach(var (id,relative) in new[]{("chrome",@"Google\Chrome\User Data"),("edge",@"Microsoft\Edge\User Data")})
        {
            var dir=Path.Combine(Local,relative);
            try {if(Directory.Exists(dir)&&SafeAncestors(dir))foreach(var profile in Directory.EnumerateDirectories(dir))
                if(SafeAncestors(profile)&&(Path.GetFileName(profile)=="Default"||Path.GetFileName(profile).StartsWith("Profile ",StringComparison.OrdinalIgnoreCase)))
                    foreach(string cache in new[]{"Cache","Code Cache","GPUCache"})Add(id+"-"+Path.GetFileName(profile)+"-"+cache,id+" "+cache,Path.Combine(profile,cache),"*","",7);
            }catch(Exception ex){Warnings.Add(dir+": "+ex.Message);}
        }
        Rules=builtins.ToList();
        if(config!=null&&File.Exists(config))
        {
            try{
                foreach(var r in JsonSerializer.Deserialize<List<Rule>>(File.ReadAllText(config))??new())
                {
                    var original=builtins.FirstOrDefault(x=>x.Id==r.Id);
                    if(original!=null){int i=Rules.FindIndex(x=>x.Id==r.Id);Rules[i]=original with{Enabled=r.Enabled,AgeDays=Math.Max(original.AgeDays,r.AgeDays),MinimumBytes=Math.Max(0,r.MinimumBytes)};}
                    else if(Path.IsPathFullyQualified(r.Root)&&Under(Path.GetFullPath(r.Root),Root)&&r.AgeDays>=0&&r.MinimumBytes>=0&&!string.IsNullOrWhiteSpace(r.Pattern)&&!Rules.Any(x=>x.Id==r.Id))
                        Rules.Add(r with{Root=Path.GetFullPath(r.Root)}); // Custom rules are diagnosis only.
                }
            }catch(Exception ex){Warnings.Add("规则文件读取失败，使用内置规则："+ex.Message);}
        }
    }
    public static bool SafeAncestors(string path)
    {
        for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p))
            if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    private bool Critical(string p)=>new[]{Path.Combine(WindowsRoot,"System32"),Path.Combine(WindowsRoot,"SysWOW64"),Path.Combine(WindowsRoot,"WinSxS"),Path.Combine(WindowsRoot,"Installer"),Path.Combine(WindowsRoot,"servicing"),Path.Combine(WindowsRoot,"SystemApps"),Path.Combine(ProgramData,"Package Cache"),@"C:\Recovery",@"C:\System Volume Information",@"C:\$Recycle.Bin",@"C:\Boot",@"C:\EFI",@"C:\Windows.old"}.Any(r=>AtOrUnder(p,r));
    private bool ProtectedName(Entry e)=>Deny.Contains(e.Extension)||e.Name.Contains(".so.",StringComparison.OrdinalIgnoreCase)||e.Name.Equals("NTUSER.DAT",StringComparison.OrdinalIgnoreCase)||e.Name.Equals("BOOTMGR",StringComparison.OrdinalIgnoreCase);
    private static bool Old(Entry e,int days,DateTime now)=>e.Created.Year>=1980&&e.Modified.Year>=1980&&days>=0&&days<=36500&&e.Created<=now.AddDays(-days)&&e.Modified<=now.AddDays(-days);
    public Decision Classify(Entry e,DateTime now)
    {
        var p=e.Path; var ext=e.Extension;
        // Adobe package inventory is an explicit read-only exception to display filtering, never deletion.
        if(!Critical(p)&&Under(p,Path.Combine(ProgramData,"Adobe","ARM"))&&Installers.Contains(ext)&&(e.Attributes&FileAttributes.ReparsePoint)==0)
            return new("Adobe 更新包",Risk.Review,"安装版本与更新状态待核实，不直接删除","adobe",false);
        if(Critical(p)||ProtectedName(e)||(e.Attributes&Block)!=0)
            return new("系统/应用保护",Risk.Protected,"关键路径、类型或属性","",false);
        bool reliable=e.Id!=0&&e.Links==1&&Under(p,Root);
        foreach(var r in Rules)
        {
            if(!r.Enabled||!Under(p,r.Root)||e.Bytes<r.MinimumBytes||!Old(e,r.AgeDays,now)||(!string.IsNullOrEmpty(r.Extension)&&!ext.Equals(r.Extension,StringComparison.OrdinalIgnoreCase))||!FileSystemName.MatchesSimpleExpression(r.Pattern,e.Name,true))continue;
            bool known=builtins.Any(x=>x.Id==r.Id);
            bool cache=r.Id.StartsWith("chrome-")||r.Id.StartsWith("edge-")||r.Id is "directx" or "nvidia-dx" or "nvidia-gl" or "amd-dx" or "amd-gl" or "intel";
            // Cache formats often have no extension. Permit only specific cache names/extensions and never generic data files.
            bool cacheFile=cache&&(ext==""||ext.Equals(".bin",StringComparison.OrdinalIgnoreCase)||ext.Equals(".cache",StringComparison.OrdinalIgnoreCase)||ext.Equals(".tmp",StringComparison.OrdinalIgnoreCase))&&!e.Name.Equals("index",StringComparison.OrdinalIgnoreCase);
            bool type=r.Id=="user-temp"?TempTypes.Contains(ext):cache?cacheFile:true;
            if(known&&type&&reliable)return new(r.Name,Risk.Low,$"已知规则；创建和修改均超过 {r.AgeDays} 天",r.Id,true);
            return new(r.Name,Risk.Review,"自定义规则或文件身份/类型未确认，仅诊断",r.Id,false);
        }
        if(Under(p,Path.Combine(ProgramData,"Adobe","ARM"))&&Installers.Contains(ext))
            return new("Adobe 更新包",Risk.Review,"安装版本与更新状态待核实，不直接删除","adobe",false);
        if(Under(p,Path.Combine(WindowsRoot,"SoftwareDistribution")))
            return new("Windows 更新缓存",Risk.System,"使用 Windows 官方维护方式","",false);
        string cat=Installers.Contains(ext)?"安装/更新包":Archives.Contains(ext)?"压缩包/镜像":Logs.Contains(ext)?(Under(p,WindowsRoot)?"系统日志/转储":"软件日志/转储"):ext.Equals(".tmp",StringComparison.OrdinalIgnoreCase)?"临时文件":Media.Contains(ext)?"个人文件":"其他大文件";
        // Only independent downloads, not arbitrary project or application data, may be manually deleted.
        bool downloads=Under(p,Root)&&Under(p,Path.Combine(Home,"Downloads"))&& !p.Split('\\').Any(x=>new[]{".git","AppData","node_modules","bin","obj","Packages","Database","Data","OneDrive"}.Contains(x,StringComparer.OrdinalIgnoreCase));
        bool manual=downloads&&reliable&&Old(e,30,now)&&(Archives.Contains(ext)||ext.Equals(".msi",StringComparison.OrdinalIgnoreCase));
        return new(cat,Risk.Review,manual?"旧下载包，须核实用途及备份":"未知用途或软件数据，仅供人工调查","",manual);
    }
    public bool IsBuiltIn(string id)=>builtins.Any(x=>x.Id==id);
    public bool CanDelete(Entry entry,Risk requested)=>Classify(entry,DateTime.UtcNow) is var d && d.CanDelete&&d.Risk==requested;
}
