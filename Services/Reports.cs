using System.Text;
using System.Text.Json;
using DiskCleaner.Models;

namespace DiskCleaner.Services;

public sealed record SnapshotEntry(string Path,long Bytes,DateTime Created,DateTime Modified);
public sealed class Snapshot
{
    public DateTime Time {get;set;}
    public long Free {get;set;}
    public bool Partial {get;set;}
    public long Errors {get;set;}
    public long Recent7 {get;set;}
    public long Recent30 {get;set;}
    public Dictionary<string,Bucket> Folders {get;set;}=new();
    public Dictionary<string,Bucket> Types {get;set;}=new();
    public Dictionary<string,Bucket> Rules {get;set;}=new();
    public Dictionary<string,long> EtlMonths {get;set;}=new();
    public Dictionary<string,long> EtlCreatedMonths {get;set;}=new();
    public List<SnapshotEntry> Candidates {get;set;}=new();
}
public static class Reports
{
    private static readonly JsonSerializerOptions Json=new(){WriteIndented=false};
    public static Snapshot Make(Inventory i)=>new(){Time=i.Time,Free=i.Free,Partial=i.Partial||i.Mode!=ScanMode.Full,Errors=i.ErrorCount,Recent7=i.Recent7,Recent30=i.Recent30,Folders=i.Folders,Types=i.Types,Rules=i.Rules,EtlMonths=i.EtlMonths,EtlCreatedMonths=i.EtlCreatedMonths,Candidates=i.Items.Select(e=>new SnapshotEntry(e.Path,e.Bytes,e.Created,e.Modified)).ToList()};
    public static void Save<T>(string path,T data){using var stream=File.Create(path);JsonSerializer.Serialize(stream,data,Json);}
    public static Snapshot Load(string path){using var stream=File.OpenRead(path);return JsonSerializer.Deserialize<Snapshot>(stream)??throw new IOException("快照不完整");}
    public static string Compare(Inventory inventory,Snapshot old)
    {
        var current=Make(inventory);
        var sb=new StringBuilder($"快照：{old.Time:g} → {current.Time:g}\r\n空闲空间变化：{(current.Free-old.Free)/1073741824.0:+0.00;-0.00;0.00} GiB\r\n注意：只比较实际扫描到的路径，访问失败、硬链接归属、筛选条件可能影响差值。\r\n");
        if(old.Partial||current.Partial)sb.AppendLine("至少一份为非完整全盘快照，差值不能视为真实增长。");
        sb.AppendLine("目录增长 TOP 50（逻辑大小）：");
        foreach(var row in current.Folders.Keys.Union(old.Folders.Keys,StringComparer.OrdinalIgnoreCase).Select(p=>(p,delta:(current.Folders.GetValueOrDefault(p)?.Logical??0)-(old.Folders.GetValueOrDefault(p)?.Logical??0))).OrderByDescending(x=>x.delta).Take(50))sb.AppendLine($"{row.delta/1073741824.0:+0.000;-0.000;0} GiB | {row.p}");
        sb.AppendLine("规则匹配变化（数量 / 逻辑大小）：");
        foreach(var key in current.Rules.Keys.Union(old.Rules.Keys)){var a=current.Rules.GetValueOrDefault(key);var b=old.Rules.GetValueOrDefault(key);sb.AppendLine($"{key} | {(a?.Files??0)-(b?.Files??0):+0;-0;0} 项 | {((a?.Logical??0)-(b?.Logical??0))/1073741824.0:+0.000;-0.000;0} GiB");}
        var prior=old.Candidates.GroupBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).ToDictionary(x=>x.Key,x=>x.First(),StringComparer.OrdinalIgnoreCase);
        var newItems=current.Candidates.Where(x=>!prior.ContainsKey(x.Path)).ToList();
        sb.AppendLine($"新增可见候选：{newItems.Count:N0} 项（并非所有新文件）");
        foreach(var row in newItems.OrderByDescending(x=>x.Bytes).Take(50))sb.AppendLine($"{row.Bytes/1048576.0:F1} MiB | {row.Path}");
        sb.AppendLine("已知候选增长 TOP 50：");
        foreach(var row in current.Candidates.Where(x=>prior.ContainsKey(x.Path)).Select(x=>(x.Path,delta:x.Bytes-prior[x.Path].Bytes)).Where(x=>x.delta>0).OrderByDescending(x=>x.delta).Take(50))sb.AppendLine($"{row.delta/1048576.0:F1} MiB | {row.Path}");
        return sb.ToString();
    }
    private static string Csv(string s)=>"\""+(s.Length>0&&"=+-@\t\r".Contains(s[0])?"'":"")+s.Replace("\"","\"\"")+"\"";
    public static void Export(string path,Inventory i)
    {
        using var w=new StreamWriter(path,false,new UTF8Encoding(true));
        w.WriteLine("文件,完整路径,扩展名,逻辑字节,分配字节,创建UTC,修改UTC,访问UTC,类别,风险,原因,可删除,状态");
        foreach(var e in i.Items)w.WriteLine(string.Join(",",Csv(e.Name),Csv(e.Path),Csv(e.Extension),e.Bytes.ToString(),e.Allocated?.ToString()??"",e.Created.ToString("o"),e.Modified.ToString("o"),e.Accessed.ToString("o"),Csv(e.Category),((int)e.Risk).ToString(),Csv(e.Reason),e.CanDelete?"是":"否",Csv(e.Status)));
    }
    public static string InventoryText(Inventory r)
    {
        var sb=new StringBuilder();
        sb.AppendLine($"扫描 {r.Mode} | {r.Time:g} | {(r.Partial?"已取消/部分结果":"遍历已结束")} | {r.Files:N0} 文件，{r.Directories:N0} 目录");
        sb.AppendLine($"逻辑大小 {r.Total.Logical/1073741824.0:F3} GiB；已读取的去重分配大小 {r.Total.Allocated/1073741824.0:F3} GiB；分配未知 {r.Total.Unknown:N0} 项");
        sb.AppendLine($"重复硬链接 {r.DuplicateLinks:N0}；跳过重解析点 {r.LinkSkipped:N0}；读取失败 {r.ErrorCount:N0}");
        if(r.Mode==ScanMode.Full&&!r.Partial)sb.AppendLine($"扫描开始的已用 {(r.Capacity-r.Free)/1073741824.0:F3} GiB；与已知分配的差 {(r.Capacity-r.Free-r.Total.Allocated)/1073741824.0:F3} GiB（非精确对账，需结合系统诊断）。");
        sb.AppendLine("分配总数不含无法访问文件、NTFS 元数据等；不能据此推断剩余差额均是垃圾。硬链接分配归属于首次遍历的路径。");
        sb.AppendLine($"近期创建（逻辑大小）：7天 {r.Recent7/1073741824.0:F2} GiB；30天 {r.Recent30/1073741824.0:F2} GiB");
        sb.AppendLine("\r\n一级和二级目录：");
        foreach(var kv in r.Folders.OrderByDescending(x=>x.Value.Logical))sb.AppendLine($"{kv.Value.Logical/1073741824.0:F3} GiB 逻辑 / {kv.Value.Allocated/1073741824.0:F3} GiB 已知分配 | {kv.Key}");
        sb.AppendLine("\r\n文件类型：");foreach(var kv in r.Types.OrderByDescending(x=>x.Value.Logical))sb.AppendLine($"{kv.Key} | {kv.Value.Files:N0} 项 | {kv.Value.Logical/1073741824.0:F3} GiB");
        sb.AppendLine("\r\n规则统计：");foreach(var kv in r.Rules.OrderByDescending(x=>x.Value.Logical))sb.AppendLine($"{kv.Key} | {kv.Value.Files:N0} 项 | {kv.Value.Logical/1073741824.0:F3} GiB");
        sb.AppendLine("\r\nETL 创建月份：");foreach(var kv in r.EtlCreatedMonths.OrderBy(x=>x.Key))sb.AppendLine($"{kv.Key} | {kv.Value:N0}");
        sb.AppendLine("\r\nETL 修改月份：");foreach(var kv in r.EtlMonths.OrderBy(x=>x.Key))sb.AppendLine($"{kv.Key} | {kv.Value:N0}");
        sb.AppendLine("\r\nETL 同名文件（非内容重复证明）TOP 100：");foreach(var kv in r.EtlNames.Where(x=>x.Value>1).OrderByDescending(x=>x.Value).Take(100))sb.AppendLine($"{kv.Value} | {kv.Key}");
        sb.AppendLine("\r\n访问失败详情（最多5000条）：");foreach(var err in r.Errors)sb.AppendLine(err);
        return sb.ToString();
    }
}
