using System.Diagnostics;
using System.Security.Cryptography;
using DiskCleaner.Models;
using DiskCleaner.Utils;

namespace DiskCleaner.Services;

public sealed class InventoryService(RuleEngine rules)
{
    private static Bucket Get(Dictionary<string,Bucket> map,string key)
    {if(!map.TryGetValue(key,out var b))map[key]=b=new();return b;}
    public Task<Inventory> ScanAsync(ScanMode mode,IProgress<ScanProgress> progress,CancellationToken token,ManualResetEventSlim pause)
        =>Task.Run(()=>Scan(mode,progress,token,pause));
    private Inventory Scan(ScanMode mode,IProgress<ScanProgress> progress,CancellationToken token,ManualResetEventSlim pause)
    {
        var drive=new DriveInfo(rules.Root);
        var result=new Inventory{Mode=mode,Free=drive.TotalFreeSpace,Capacity=drive.TotalSize};
        var watch=Stopwatch.StartNew();
        var now=DateTime.UtcNow;
        var stack=new Stack<string>();
        if(mode==ScanMode.Quick)
        {
            foreach(var root in rules.Rules.Where(x=>x.Enabled&&rules.IsBuiltIn(x.Id)).Select(x=>x.Root).Distinct(StringComparer.OrdinalIgnoreCase))
                try{if((File.GetAttributes(root)&FileAttributes.Directory)!=0)stack.Push(root);}
                catch(FileNotFoundException){}catch(DirectoryNotFoundException){}catch(Exception ex){result.Error(root,ex);}
        }
        else stack.Push(rules.Root);
        var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hardLinks=new HashSet<(uint,ulong)>();
        long last=0;
        try{
            while(stack.Count>0)
            {
                token.ThrowIfCancellationRequested();pause.Wait(token);
                string dir=stack.Pop();
                if(!visited.Add(dir))continue;
                try{
                    if(!RuleEngine.SafeAncestors(dir)){result.LinkSkipped++;continue;}
                    result.Directories++;
                    foreach(var p in Directory.EnumerateFileSystemEntries(dir))
                    {
                        token.ThrowIfCancellationRequested();pause.Wait(token);
                        try{
                            var attr=File.GetAttributes(p);
                            if((attr&FileAttributes.ReparsePoint)!=0){result.LinkSkipped++;continue;}
                            if((attr&FileAttributes.Directory)!=0){stack.Push(p);continue;}
                            Entry e;
                            try{e=NativeFiles.Inspect(p);}
                            catch(Exception ex){result.Error(p,ex);e=NativeFiles.Fallback(p);}
                            var d=rules.Classify(e,now);
                            e=e with{Category=d.Category,Risk=d.Risk,Reason=d.Reason,RuleId=d.RuleId,CanDelete=d.CanDelete};
                            result.Files++;
                            bool unique=e.Links<=1||e.Id==0||hardLinks.Add((e.Volume,e.Id));
                            if(!unique)result.DuplicateLinks++;
                            result.Total.Add(e,unique);
                            var relative=Path.GetRelativePath(rules.Root,p).Split('\\');
                            for(int depth=1;depth<=Math.Min(relative.Length-1, RuleEngine.Under(p,Path.Combine(rules.WindowsRoot,"System32","DriverStore","FileRepository"))?5:2);depth++)
                                Get(result.Folders,Path.Combine(rules.Root,Path.Combine(relative.Take(depth).ToArray()))).Add(e,unique);
                            if(relative.Length==1)Get(result.Folders,rules.Root+"[根目录文件]").Add(e,unique);
                            Get(result.Types,string.IsNullOrEmpty(e.Extension)?"(无扩展名)":e.Extension).Add(e,unique);
                            if(e.RuleId!="")Get(result.Rules,e.RuleId).Add(e,unique);
                            if(e.Created>=now.AddDays(-7))result.Recent7+=e.Bytes;
                            if(e.Created>=now.AddDays(-30))result.Recent30+=e.Bytes;
                            bool etl=RuleEngine.Under(p,Path.Combine(rules.WindowsRoot,"Temp"))&&e.Name.StartsWith("WindowsUpdate",StringComparison.OrdinalIgnoreCase)&&e.Extension.Equals(".etl",StringComparison.OrdinalIgnoreCase);
                            if(etl){
                                string month=e.Modified.ToString("yyyy-MM");
                                result.EtlMonths[month]=result.EtlMonths.GetValueOrDefault(month)+1;
                                string created=e.Created.ToString("yyyy-MM");result.EtlCreatedMonths[created]=result.EtlCreatedMonths.GetValueOrDefault(created)+1;
                                result.EtlNames[e.Name]=result.EtlNames.GetValueOrDefault(e.Name)+1;
                            }
                            // No per-file minimum for known rules / ETL. The virtual grid stores candidate metadata, not one GUI row per file.
                            bool show=mode switch{
                                ScanMode.Quick=>e.Risk==Risk.Low,
                                ScanMode.Large=>e.Bytes>=10*1048576L,
                                ScanMode.Duplicates=>e.Bytes>=1048576L,
                                _=>etl||e.RuleId!=""||e.Bytes>=10*1048576L||((e.Category.Contains("日志")||e.Category.Contains("安装")||e.Category.Contains("更新")||e.Category.Contains("压缩")||e.Category=="临时文件")&&e.Bytes>=1048576L)
                            };
                            if(show)result.Items.Add(e);
                        }catch(Exception ex) when(ex is not OperationCanceledException){result.Error(p,ex);}
                        if(watch.ElapsedMilliseconds-last>=300){last=watch.ElapsedMilliseconds;progress.Report(new(result.Files,result.Directories,result.ErrorCount,dir,watch.Elapsed));}
                    }
                }catch(Exception ex) when(ex is not OperationCanceledException){result.Error(dir,ex);}
            }
        }catch(OperationCanceledException){result.Partial=true;}
        progress.Report(new(result.Files,result.Directories,result.ErrorCount,"扫描结束",watch.Elapsed));
        return result;
    }
    public static Task<List<(string Hash,List<Entry> Entries)>> DuplicatesAsync(Inventory inventory,IProgress<string> progress,CancellationToken token)
        =>Task.Run(()=>{
            var groups=new List<(string,List<Entry>)>();
            foreach(var g in inventory.Items.Where(x=>x.Id!=0&&x.Risk!=Risk.Protected&&x.Bytes>0)
                    .GroupBy(x=>(x.Name.ToUpperInvariant(),x.Bytes)).Where(g=>g.Count()>1))
            {
                var hashed=new Dictionary<string,List<Entry>>();
                foreach(var e in g.DistinctBy(x=>(x.Volume,x.Id)))
                {
                    token.ThrowIfCancellationRequested();progress.Report("校验内容："+e.Path);
                    try{
                        if(!RuleEngine.SafeAncestors(e.Path))continue;
                        using var stream=new FileStream(e.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
                        var actual=NativeFiles.Inspect(e.Path);
                        if(actual.Id!=e.Id||actual.Volume!=e.Volume||actual.Modified!=e.Modified||actual.Bytes!=e.Bytes)continue;
                        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                        byte[] buffer=new byte[1024*1024];int n;
                        while((n=stream.Read(buffer))>0){token.ThrowIfCancellationRequested();sha.AppendData(buffer,0,n);}
                        string hash=Convert.ToHexString(sha.GetHashAndReset());
                        if(!hashed.TryGetValue(hash,out var list))hashed[hash]=list=new();list.Add(e);
                    }catch(Exception ex) when(ex is not OperationCanceledException){inventory.Error(e.Path,ex);}
                }
                foreach(var pair in hashed.Where(x=>x.Value.Count>1))groups.Add((pair.Key,pair.Value));
            }
            return groups;
        },token);
}
