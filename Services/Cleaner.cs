using DiskCleaner.Models;
using DiskCleaner.Utils;

namespace DiskCleaner.Services;

public sealed record CleanProgress(int Done,int Total,string Path);
public sealed record CleanLine(string Path,string Category,long Logical,string Status,string Detail);
public sealed class CleanReport
{
    public DateTime Started {get;set;}=DateTime.Now;
    public DateTime Ended {get;set;}
    public long Before {get;set;}
    public long After {get;set;}
    public List<CleanLine> Lines {get;}=new();
    public long Freed=>After-Before;
}
public sealed class Cleaner(RuleEngine rules)
{
    public Task<CleanReport> CleanAsync(IReadOnlyList<Entry> entries,bool lowOnly,IProgress<CleanProgress> progress,CancellationToken token)=>Task.Run(()=>{
        var report=new CleanReport{Before=new DriveInfo(rules.Root).TotalFreeSpace};
        int done=0;
        foreach(var e in entries.DistinctBy(x=>x.Path,StringComparer.OrdinalIgnoreCase))
        {
            if(token.IsCancellationRequested){report.Lines.Add(new(e.Path,e.Category,e.Bytes,"跳过","用户停止"));continue;}
            try{
                if(!e.CanDelete||(int)e.Risk>(int)Risk.Review||(lowOnly&&e.Risk!=Risk.Low)||!RuleEngine.SafeAncestors(e.Path))throw new IOException("不符合清理权限");
                NativeFiles.Delete(e,current=>rules.CanDelete(current,e.Risk));
                report.Lines.Add(new(e.Path,e.Category,e.Bytes,"成功","已标记永久删除并关闭句柄"));
            }catch(Exception ex){report.Lines.Add(new(e.Path,e.Category,e.Bytes,"跳过/失败",ex.Message));}
            done++;if(done%100==0||done==entries.Count)progress.Report(new(done,entries.Count,e.Path));
        }
        report.After=new DriveInfo(rules.Root).TotalFreeSpace;report.Ended=DateTime.Now;
        return report;
    });
}
