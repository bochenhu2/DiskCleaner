using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DiskCleaner.Services;

public sealed record CommandResult(string Command,int ExitCode,string Output);
public static class SystemTools
{
    public static bool IsAdmin()=>new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    public static async Task<CommandResult> RunAsync(string executable,params string[] args)
    {
        string file=Path.Combine(Environment.SystemDirectory,executable);
        var psi=new ProcessStartInfo(file){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        // PowerShell commands explicitly emit UTF-8. Native commands use console OEM encoding when available.
        if(executable.StartsWith("WindowsPowerShell",StringComparison.OrdinalIgnoreCase)){psi.StandardOutputEncoding=Encoding.UTF8;psi.StandardErrorEncoding=Encoding.UTF8;}
        else{Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);var enc=Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage);psi.StandardOutputEncoding=enc;psi.StandardErrorEncoding=enc;}
        foreach(var a in args)psi.ArgumentList.Add(a);
        using var p=Process.Start(psi)??throw new IOException("无法启动系统工具");
        var o=p.StandardOutput.ReadToEndAsync();var e=p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return new(executable+" "+string.Join(" ",args),p.ExitCode,await o+"\r\n"+await e);
    }
    public static Task<CommandResult> AnalyzeComponents()=>RunAsync("dism.exe","/Online","/Cleanup-Image","/AnalyzeComponentStore");
    public static Task<CommandResult> CleanComponents()=>RunAsync("dism.exe","/Online","/Cleanup-Image","/StartComponentCleanup");
    public static Task<CommandResult> ShadowStorage()=>RunAsync("vssadmin.exe","list","shadowstorage","/for=C:");
    public static Task<CommandResult> Shadows()=>RunAsync("vssadmin.exe","list","shadows","/for=C:");
    public static Task<CommandResult> DeleteShadow(Guid id)=>RunAsync("vssadmin.exe","delete","shadows","/for=C:","/shadow="+id.ToString("B"),"/quiet");
    public static Task<CommandResult> Allocation()=>RunAsync("fsutil.exe","volume","allocationreport","C:");
    public static Task<CommandResult> Ntfs()=>RunAsync("fsutil.exe","fsinfo","ntfsinfo","C:");
    public static Task<CommandResult> DriverInventory()=>PowerShell(@"
$ErrorActionPreference='Stop'
$bound=@(Get-CimInstance Win32_PnPSignedDriver | Select-Object DeviceName,DeviceID,InfName,DriverVersion)
$devices=@(Get-PnpDevice)
$dependencies=foreach($dev in $devices){try{$inf=(Get-PnpDeviceProperty -InstanceId $dev.InstanceId -KeyName 'DEVPKEY_Device_DriverInfPath' -ErrorAction Stop).Data;[pscustomobject]@{Device=$dev.FriendlyName;ID=$dev.InstanceId;Inf=$inf;Status=$dev.Status}}catch{[pscustomobject]@{Device=$dev.FriendlyName;ID=$dev.InstanceId;Inf='UNKNOWN';Status=$dev.Status}}}
$used=@($bound.InfName)+@($dependencies.Inf)
function Get-PackageBytes([string]$inf){
 try {$dir=Split-Path -LiteralPath $inf; $pending=New-Object 'System.Collections.Generic.Stack[string]';$pending.Push($dir);[long]$sum=0
 while($pending.Count -gt 0){$folder=Get-Item -LiteralPath ($pending.Pop()) -Force -ErrorAction Stop;if($folder.Attributes -band [IO.FileAttributes]::ReparsePoint){continue};foreach($it in (Get-ChildItem -LiteralPath $folder.FullName -Force -ErrorAction Stop)){if($it.Attributes -band [IO.FileAttributes]::ReparsePoint){continue};if($it.PSIsContainer){$pending.Push($it.FullName)}else{$sum+=$it.Length}}};return [math]::Round($sum/1GB,3)
 }catch{return 'UNKNOWN'}
}
$packages=Get-WindowsDriver -Online | Group-Object ProviderName,ClassName,@{Expression={Split-Path $_.OriginalFileName -Leaf}}
foreach($g in $packages){'=== '+$g.Name+' ===';$reserve=$false;foreach($d in ($g.Group | Sort-Object Date,Version -Descending)){$state=if($used -contains $d.Driver){'BOUND - KEEP'}elseif(!$reserve){$reserve=$true;'ROLLBACK CANDIDATE - KEEP'}else{'UNVERIFIED OLD PACKAGE - DIAGNOSIS ONLY'};$d | Select-Object Driver,OriginalFileName,ProviderName,ClassName,Date,Version,@{N='LogicalGiB';E={Get-PackageBytes $_.OriginalFileName}},@{N='State';E={$state}} | Format-List | Out-String -Width 250}}
'=== DEVICE BINDINGS (CIM) ===';$bound|Format-Table -AutoSize | Out-String -Width 250
'=== PRESENT AND NONPRESENT DEVICE DEPENDENCIES ===';$dependencies | Format-Table -AutoSize | Out-String -Width 250
");
    public static Task<CommandResult> PowerShell(string script)=>RunAsync(@"WindowsPowerShell\v1.0\powershell.exe","-NoProfile","-NonInteractive","-Command","[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); "+script);
    public static string AdobeVersions()
    {
        var sb=new StringBuilder();
        foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        try{using var root=RegistryKey.OpenBaseKey(hive,view);using var uninstall=root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if(uninstall==null)continue;
            foreach(var key in uninstall.GetSubKeyNames()){using var app=uninstall.OpenSubKey(key);string name=app?.GetValue("DisplayName")?.ToString()??"";
                if(!name.Contains("Adobe",StringComparison.OrdinalIgnoreCase))continue;
                string loc=app?.GetValue("InstallLocation")?.ToString()??"";
                sb.AppendLine($"{name} | 注册表版本 {app?.GetValue("DisplayVersion")} | {loc}");
                if(!string.IsNullOrWhiteSpace(loc))foreach(var rel in new[]{@"Acrobat.exe",@"Acrobat\Acrobat.exe",@"Reader\AcroRd32.exe",@"AcroRd32.exe"}){
                    var path=Path.Combine(loc,rel);if(File.Exists(path))sb.AppendLine("EXE "+FileVersionInfo.GetVersionInfo(path).FileVersion+" | "+path);}
            }
        }catch(Exception ex){sb.AppendLine(ex.Message);}
        return sb.Length==0?"未发现 Adobe 注册表信息":sb.ToString();
    }
}
