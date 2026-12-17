namespace DiskCleaner.Models;

public enum Risk { Low=1, Review=2, System=3, Protected=4 }
public enum ScanMode { Full, Quick, History, Large, Duplicates }
public sealed record Entry(string Path, long Bytes, long? Allocated, DateTime Created, DateTime Modified, DateTime Accessed,
    uint Volume, ulong Id, uint Links, FileAttributes Attributes, string Category, Risk Risk, string Reason, string RuleId, bool CanDelete)
{
    public string Status { get; set; } = "待处理";
    public string Name => System.IO.Path.GetFileName(Path);
    public string Extension => System.IO.Path.GetExtension(Path);
}
public sealed class Bucket
{
    public long Files {get;set;}
    public long Logical {get;set;}
    public long Allocated {get;set;}
    public long Unknown {get;set;}
    public void Add(Entry e, bool unique) { Files++; Logical+=e.Bytes; if(unique) { if(e.Allocated is long n) Allocated+=n; else Unknown++; } }
}
public sealed record ScanProgress(long Files,long Directories,long Errors,string Path,TimeSpan Elapsed);
public sealed class Inventory
{
    public DateTime Time {get;set;}=DateTime.Now;
    public long Free {get;set;}
    public long Capacity {get;set;}
    public long Files {get;set;}
    public long Directories {get;set;}
    public long ErrorCount {get;set;}
    public long LinkSkipped {get;set;}
    public long DuplicateLinks {get;set;}
    public bool Partial {get;set;}
    public ScanMode Mode {get;set;}
    public long Recent7 {get;set;}
    public long Recent30 {get;set;}
    public Bucket Total {get;}=new();
    public Dictionary<string,Bucket> Folders {get;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,Bucket> Types {get;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,Bucket> Rules {get;}=new();
    public Dictionary<string,long> EtlMonths {get;}=new();
    public Dictionary<string,long> EtlCreatedMonths {get;}=new();
    public Dictionary<string,int> EtlNames {get;}=new(StringComparer.OrdinalIgnoreCase);
    public List<Entry> Items {get;}=new();
    public List<string> Errors {get;}=new();
    public void Error(string path,Exception ex){ErrorCount++;if(Errors.Count<5000)Errors.Add(path+" | "+ex.Message);}
}
public sealed record Rule(string Id,string Name,string Root,string Pattern,string Extension,int AgeDays,long MinimumBytes,bool Enabled=true);
public sealed record Decision(string Category,Risk Risk,string Reason,string RuleId,bool CanDelete);
