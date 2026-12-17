using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using DiskCleaner.Models;

namespace DiskCleaner.Utils;

internal static class NativeFiles
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Info {
        public uint Attr, CreateLo,CreateHi,AccessLo,AccessHi,WriteLo,WriteHi,Volume,SizeHi,SizeLo,Links,IndexHi,IndexLo;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Standard {public long Allocation,End;public uint Links;public byte DeletePending,Directory;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern SafeFileHandle CreateFileW(string p,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle h,out Info i);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle h,int kind,out Standard s,uint size);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle h,StringBuilder s,uint cap,uint flags);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle h,int kind,ref byte data,uint size);

    private static string Extended(string p)=>@"\\?\"+Path.GetFullPath(p);
    private static SafeFileHandle Open(string path,bool deleting=false)
    {
        // OPEN_REPARSE_POINT; BACKUP_SEMANTICS only for metadata, no backup privileges enabled.
        var h=CreateFileW(Extended(path),deleting?0x10080u:0x80u,deleting?0u:7u,IntPtr.Zero,3,0x02200000,IntPtr.Zero);
        if(h.IsInvalid){var e=new Win32Exception(Marshal.GetLastWin32Error());h.Dispose();throw e;}
        return h;
    }
    private static ulong Join(uint hi,uint lo)=>((ulong)hi<<32)|lo;
    private static DateTime Time(uint hi,uint lo)=>DateTime.FromFileTimeUtc((long)Join(hi,lo));
    private static Entry Read(SafeFileHandle h,string path)
    {
        if(!GetFileInformationByHandle(h,out var i))throw new Win32Exception(Marshal.GetLastWin32Error());
        long? allocated=GetFileInformationByHandleEx(h,1,out var s,(uint)Marshal.SizeOf<Standard>())?s.Allocation:null;
        return new(path,(long)Join(i.SizeHi,i.SizeLo),allocated,Time(i.CreateHi,i.CreateLo),Time(i.WriteHi,i.WriteLo),Time(i.AccessHi,i.AccessLo),i.Volume,Join(i.IndexHi,i.IndexLo),i.Links,(FileAttributes)i.Attr,"",Risk.Protected,"","",false);
    }
    public static Entry Inspect(string path)
    {
        using var h=Open(path);
        return Read(h,path);
    }
    public static Entry Fallback(string path)
    {
        var f=new FileInfo(path);
        return new(path,f.Length,null,f.CreationTimeUtc,f.LastWriteTimeUtc,f.LastAccessTimeUtc,0,0,0,f.Attributes,"",Risk.Protected,"无法读取文件标识","",false);
    }
    public static void Delete(Entry planned,Func<Entry,bool> verify)
    {
        // No sharing: if file is in use, fail instead of forcing or closing other handles.
        using var h=Open(planned.Path,true);
        var final=new StringBuilder(32768);
        uint n=GetFinalPathNameByHandleW(h,final,(uint)final.Capacity,0);
        if(n==0||n>=final.Capacity||!string.Equals(final.ToString(),Extended(planned.Path),StringComparison.OrdinalIgnoreCase))
            throw new IOException("最终路径变化或经过重解析点");
        var current=Read(h,planned.Path);
        if(current.Id==0||current.Volume!=planned.Volume||current.Id!=planned.Id||current.Links!=1||current.Bytes!=planned.Bytes||current.Modified!=planned.Modified||current.Created!=planned.Created||!verify(current))
            throw new IOException("文件身份、状态或保护规则发生变化");
        // Delete by verified handle; never reopen by path to delete.
        byte yes=1;
        if(!SetFileInformationByHandle(h,4,ref yes,1))throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
