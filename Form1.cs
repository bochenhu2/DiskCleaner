using System.Diagnostics;
using System.Text;
using System.Text.Json;
using DiskCleaner.Models;
using DiskCleaner.Services;

namespace DiskCleaner;

public partial class Form1 : Form
{
    private readonly Label disk=new(){AutoSize=true,Font=new Font("Microsoft YaHei UI",15,FontStyle.Bold)};
    private readonly ProgressBar bar=new(){Dock=DockStyle.Fill,Height=15};
    private readonly Label status=new(){Dock=DockStyle.Fill,AutoEllipsis=true,Text="准备就绪"};
    private readonly Label totals=new(){Dock=DockStyle.Fill,AutoEllipsis=true};
    private readonly Label selectedText=new(){Dock=DockStyle.Fill,AutoEllipsis=true};
    private readonly DataGridView grid=new(){Dock=DockStyle.Fill,VirtualMode=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Color.White,AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None};
    private readonly ComboBox risk=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=145};
    private readonly ComboBox category=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=175};
    private readonly ComboBox ageField=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=115};
    private readonly NumericUpDown age=new(){Minimum=0,Maximum=36500,Value=0,Width=75};
    private readonly NumericUpDown size=new(){Minimum=0,Maximum=10000000,Value=0,Width=90};
    private readonly TextBox search=new(){PlaceholderText="搜索文件名或完整路径",Width=240};
    private readonly TextBox folder=new(){PlaceholderText="目录前缀（双击目录统计可填入）",Width=250};
    private readonly TextBox pathBox=new(){ReadOnly=true,Dock=DockStyle.Fill};
    private readonly List<Button> actions=new();
    private readonly Button stop=new(){Text="停止",AutoSize=true,Enabled=false};
    private readonly Button pauseButton=new(){Text="暂停",AutoSize=true,Enabled=false};
    private readonly ManualResetEventSlim pause=new(true);
    private CancellationTokenSource? cts;
    private bool busy, updating;
    private Inventory? inventory;
    private List<Entry> visible=new();
    private readonly HashSet<string> selected=new(StringComparer.OrdinalIgnoreCase);
    private RuleEngine rules=new();
    private string? configPath;
    private string? lastExternalFolder;
    private int sortColumn=3;
    private bool descending=true;
    private CleanReport? lastClean;
    private readonly List<CommandResult> toolReports=new();

    public Form1()
    {
        InitializeComponent();
        string pointer=Path.Combine(AppContext.BaseDirectory,"rules-location.txt");
        try{if(File.Exists(pointer)){var candidate=File.ReadAllText(pointer).Trim();if(File.Exists(candidate)){configPath=candidate;rules=new RuleEngine(configPath);}}}catch{}
        Text="C盘空间管家 · 深度诊断"; Font=new Font("Microsoft YaHei UI",10);
        ClientSize=new Size(1230,760);MinimumSize=new Size(900,580);StartPosition=FormStartPosition.CenterScreen;WindowState=FormWindowState.Maximized;
        BackColor=Color.FromArgb(243,246,250);
        BuildUI();RefreshDisk();
        FormClosing+=(_,e)=>{if(busy){e.Cancel=true;MessageBox.Show(this,"后台任务尚未结束，请先停止扫描或等待系统维护完成。");}};
    }
    private static FlowLayoutPanel Flow()=>new(){Dock=DockStyle.Fill,AutoScroll=true,WrapContents=true,Padding=new Padding(4)};
    private Button Add(FlowLayoutPanel panel,string name,Action click,bool enabledWhileBusy=false)
    {
        var b=new Button{Text=name,AutoSize=true,Height=32,Padding=new Padding(5,0,5,0),FlatStyle=FlatStyle.Flat,BackColor=Color.White};
        b.Click+=(_,_)=>click();panel.Controls.Add(b);if(!enabledWhileBusy)actions.Add(b);return b;
    }
    private void BuildUI()
    {
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=9,Padding=new Padding(12)};
        layout.RowStyles.Add(new(SizeType.Absolute,35));layout.RowStyles.Add(new(SizeType.Absolute,18));
        layout.RowStyles.Add(new(SizeType.Absolute,77));layout.RowStyles.Add(new(SizeType.Absolute,77));layout.RowStyles.Add(new(SizeType.Absolute,72));layout.RowStyles.Add(new(SizeType.Absolute,28));layout.RowStyles.Add(new(SizeType.Percent,100));layout.RowStyles.Add(new(SizeType.Absolute,32));layout.RowStyles.Add(new(SizeType.Absolute,78));
        layout.Controls.Add(disk,0,0);layout.Controls.Add(bar,0,1);
        var top=Flow();
        Add(top,"全盘深度扫描",()=>_=ScanAsync(ScanMode.Full));Add(top,"快速垃圾扫描",()=>_=ScanAsync(ScanMode.Quick));Add(top,"历史垃圾扫描",()=>_=ScanAsync(ScanMode.History));Add(top,"大文件扫描",()=>_=ScanAsync(ScanMode.Large));Add(top,"重复文件扫描",()=>_=FindDuplicates());
        Add(top,"驱动仓库分析",()=>_=RunTool(SystemTools.DriverInventory,"驱动仓库"));Add(top,"系统空间分析",()=>_=SystemAnalysis());
        Add(top,"Adobe 版本",()=>ShowText("Adobe 安装版本（只读）",SystemTools.AdobeVersions()));Add(top,"刷新容量",RefreshDisk,true);
        stop.Click+=(_,_)=>{cts?.Cancel();pause.Set();};pauseButton.Click+=(_,_)=>{if(pause.IsSet){pause.Reset();pauseButton.Text="继续";}else{pause.Set();pauseButton.Text="暂停";}};
        top.Controls.Add(stop);top.Controls.Add(pauseButton);layout.Controls.Add(top,0,2);
        var second=Flow();
        Add(second,"一键安全清理",()=>_=OneClick()).BackColor=Color.FromArgb(205,235,220);
        Add(second,"永久删除选中",()=>_=DeleteSelected()).ForeColor=Color.DarkRed;
        Add(second,"目录/规则统计",DirectoryDialog);Add(second,"保存快照",()=>_=SaveSnapshot());Add(second,"比较快照",()=>_=CompareSnapshot());
        Add(second,"导出扫描 CSV",()=>_=Export());Add(second,"保存清理报告",()=>_=SaveCleanupReport());Add(second,"规则配置",RulesDialog);Add(second,"系统专项维护",SystemDialog);
        layout.Controls.Add(second,0,3);
        var filters=Flow();risk.Items.AddRange(new object[]{"建议清理（L1/L2）","仅可删除","L1 低风险","L2 人工确认","L3 系统管理","L4 保护（只读）","全部（含保护）"});risk.SelectedIndex=0;
        category.Items.Add("全部分类");category.SelectedIndex=0;ageField.Items.AddRange(new object[]{"最后修改","创建时间","最后访问"});ageField.SelectedIndex=0;
        filters.Controls.AddRange(new Control[]{risk,category,new Label{Text="≥ MB",AutoSize=true},size,new Label{Text="天数 ≥",AutoSize=true},age,ageField,search,folder});
        foreach(var cb in new[]{risk,category,ageField})cb.SelectedIndexChanged+=(_,_)=>ApplyFilter();
        age.ValueChanged+=(_,_)=>ApplyFilter();size.ValueChanged+=(_,_)=>ApplyFilter();search.TextChanged+=(_,_)=>ApplyFilter();folder.TextChanged+=(_,_)=>ApplyFilter();
        layout.Controls.Add(filters,0,4);layout.Controls.Add(totals,0,5);
        grid.Columns.Add(new DataGridViewCheckBoxColumn{Name="pick",HeaderText="选",Width=44});
        foreach(var (name,width) in new[]{("文件名",220),("完整路径",340),("逻辑 MB",95),("分配 MB",95),("创建时间",135),("修改时间",135),("访问时间",135),("分类",150),("风险",105),("原因 / 建议",310),("状态",100),("扩展名",85)})
            grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=name,Width=width,ReadOnly=true,SortMode=DataGridViewColumnSortMode.Programmatic});
        grid.RowTemplate.Height=27;
        grid.CellValueNeeded+=(_,e)=>{if(e.RowIndex<0||e.RowIndex>=visible.Count)return;var x=visible[e.RowIndex];e.Value=e.ColumnIndex switch{0=>selected.Contains(x.Path),1=>x.Name,2=>x.Path,3=>MB(x.Bytes),4=>x.Allocated is long n?MB(n):"未知",5=>Date(x.Created),6=>Date(x.Modified),7=>Date(x.Accessed),8=>x.Category,9=>"L"+(int)x.Risk+(x.CanDelete?" 可选":" 只读"),10=>x.Reason,11=>x.Status,12=>x.Extension,_=>""};};
        grid.CellValuePushed+=(_,e)=>{if(e.ColumnIndex!=0||e.RowIndex<0||e.RowIndex>=visible.Count)return;var x=visible[e.RowIndex];if(x.CanDelete&&x.Status=="待处理"&&e.Value is true)selected.Add(x.Path);else selected.Remove(x.Path);UpdateSelection();};
        grid.CellBeginEdit+=(_,e)=>{if(e.RowIndex<0||e.RowIndex>=visible.Count||e.ColumnIndex!=0||!visible[e.RowIndex].CanDelete||visible[e.RowIndex].Status!="待处理"||busy)e.Cancel=true;};
        grid.CurrentCellDirtyStateChanged+=(_,_)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
        grid.CellFormatting+=(_,e)=>{if(e.RowIndex>=0&&e.RowIndex<visible.Count&&!visible[e.RowIndex].CanDelete)e.CellStyle.ForeColor=Color.DimGray;};
        grid.ColumnHeaderMouseClick+=(_,e)=>{if(e.ColumnIndex==0)return;descending=sortColumn==e.ColumnIndex?!descending:true;sortColumn=e.ColumnIndex;ApplyFilter();};
        grid.SelectionChanged+=(_,_)=>{if(grid.CurrentCell is {RowIndex:var i}&&i>=0&&i<visible.Count)pathBox.Text=visible[i].Path;else pathBox.Clear();};
        grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)OpenDirectory();};
        layout.Controls.Add(grid,0,6);layout.Controls.Add(pathBox,0,7);
        var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1};bottom.RowStyles.Add(new(SizeType.Absolute,43));bottom.RowStyles.Add(new(SizeType.Percent,100));
        var sel=Flow();Add(sel,"全选当前可删",()=>SelectVisible(false));Add(sel,"反选当前",()=>SelectVisible(true));Add(sel,"取消全选",()=>{selected.Clear();grid.Invalidate();UpdateSelection();});Add(sel,"打开目录",OpenDirectory);Add(sel,"复制路径",()=>{if(pathBox.TextLength>0)Clipboard.SetText(pathBox.Text);});
        selectedText.AutoSize=true;sel.Controls.Add(selectedText);bottom.Controls.Add(sel,0,0);bottom.Controls.Add(status,0,1);layout.Controls.Add(bottom,0,8);
        Controls.Add(layout);
    }
    private static string MB(long n)=>(n/1048576.0).ToString("F2");
    private static string GB(long n)=>(n/1073741824.0).ToString("F2")+" GiB";
    private static string Date(DateTime d)=>d.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    private void RefreshDisk(){
        try{var d=new DriveInfo(@"C:\");disk.Text=$"Windows (C:)    剩余 {GB(d.TotalFreeSpace)} / {GB(d.TotalSize)}    已用 {GB(d.TotalSize-d.TotalFreeSpace)}    {(100.0*(d.TotalSize-d.TotalFreeSpace)/d.TotalSize):F1}%    |    {(SystemTools.IsAdmin()?"管理员":"普通权限")}";bar.Value=(int)Math.Clamp(100.0*(d.TotalSize-d.TotalFreeSpace)/d.TotalSize,0,100);}catch(Exception ex){disk.Text=ex.Message;}}
    private void BeginBusy(bool cancel,bool pausable=false){busy=true;cts=new();pause.Set();foreach(var b in actions)b.Enabled=false;stop.Enabled=cancel;pauseButton.Enabled=pausable;pauseButton.Text="暂停";grid.ReadOnly=true;}
    private void EndBusy(){busy=false;cts?.Dispose();cts=null;pause.Set();stop.Enabled=pauseButton.Enabled=false;pauseButton.Text="暂停";grid.ReadOnly=false;foreach(var b in actions)b.Enabled=true;RefreshDisk();}
    private async Task ScanAsync(ScanMode mode)
    {
        if(busy)return;
        BeginBusy(true,true);selected.Clear();inventory=null;visible.Clear();grid.RowCount=0;totals.Text="扫描中（只读）...";
        try{
            rules=new RuleEngine(configPath);
            var p=new Progress<ScanProgress>(x=>status.Text=$"文件 {x.Files:N0} | 目录 {x.Directories:N0} | 失败 {x.Errors:N0} | {x.Elapsed.TotalSeconds:F0}s | {x.Path}");
            inventory=await new InventoryService(rules).ScanAsync(mode,p,cts!.Token,pause);
            updating=true;category.Items.Clear();category.Items.Add("全部分类");category.Items.AddRange(inventory.Items.Select(x=>x.Category).Distinct().OrderBy(x=>x).Cast<object>().ToArray());category.SelectedIndex=0;updating=false;
            if(mode==ScanMode.Large){risk.SelectedIndex=6;size.Value=10;}else{risk.SelectedIndex=0;size.Value=0;}age.Value=mode==ScanMode.History?30:0;search.Clear();folder.Clear();
            status.Text=$"{(inventory.Partial?"已取消，保留部分结果":"扫描完成")}；链接跳过 {inventory.LinkSkipped:N0}，读取失败 {inventory.ErrorCount:N0}。"+string.Join("；",rules.Warnings);
            ApplyFilter();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"扫描失败");}
        finally{EndBusy();}
    }
    private bool Match(Entry x)
    {
        var ri=risk.SelectedIndex;
        if(ri==0&&x.Risk is not (Risk.Low or Risk.Review))return false;
        if(ri==1&&!x.CanDelete)return false;
        if(ri>=2&&ri<=5&&(int)x.Risk!=ri-1)return false;
        if(category.SelectedIndex>0&&x.Category!=category.Text)return false;
        if(x.Bytes<(long)size.Value*1048576L)return false;
        DateTime dt=ageField.SelectedIndex switch{1=>x.Created,2=>x.Accessed,_=>x.Modified};
        if(age.Value>0&&dt>DateTime.UtcNow.AddDays(-(double)age.Value))return false;
        if(search.TextLength>0&&!x.Path.Contains(search.Text,StringComparison.OrdinalIgnoreCase))return false;
        if(folder.TextLength>0&&!RuleEngine.Under(x.Path,folder.Text))return false;
        return true;
    }
    private void ApplyFilter(){
        if(updating||inventory==null)return;
        grid.EndEdit();
        IEnumerable<Entry> v=inventory.Items.Where(Match);
        // Numeric and temporal sort, not formatted-text sort.
        visible=sortColumn switch{
            1=>Order(v,x=>x.Name),2=>Order(v,x=>x.Path),4=>Order(v,x=>x.Allocated??-1),5=>Order(v,x=>x.Created),6=>Order(v,x=>x.Modified),7=>Order(v,x=>x.Accessed),8=>Order(v,x=>x.Category),9=>Order(v,x=>(int)x.Risk),10=>Order(v,x=>x.Reason),11=>Order(v,x=>x.Status),12=>Order(v,x=>x.Extension),_=>Order(v,x=>x.Bytes)};
        grid.RowCount=visible.Count;grid.Invalidate();
        totals.Text=$"已调查 {inventory.Files:N0} 文件 / {inventory.Directories:N0} 目录 | 候选视图 {visible.Count:N0} 项 | L1 {GB(inventory.Items.Where(x=>x.Risk==Risk.Low&&x.Status=="待处理").Sum(x=>x.Bytes))} 逻辑 | 已知分配 {GB(inventory.Total.Allocated)}（非可释放量）";
        UpdateSelection();
    }
    private List<Entry> Order<T>(IEnumerable<Entry> v,Func<Entry,T> key)=> (descending?v.OrderByDescending(key):v.OrderBy(key)).ToList();
    private void SelectVisible(bool invert){grid.EndEdit();foreach(var x in visible.Where(x=>x.CanDelete&&x.Status=="待处理")){if(invert&&selected.Contains(x.Path))selected.Remove(x.Path);else selected.Add(x.Path);}grid.Invalidate();UpdateSelection();}
    private void UpdateSelection(){if(inventory==null)return;var picks=inventory.Items.Where(x=>selected.Contains(x.Path)&&x.CanDelete&&x.Status=="待处理").ToList();selectedText.Text=$"已选 {picks.Count:N0} 项 / {GB(picks.Sum(x=>x.Bytes))} 逻辑；已知分配 {GB(picks.Sum(x=>x.Allocated??0))}";}
    private async Task OneClick(){if(busy)return;await ScanAsync(ScanMode.Quick);if(inventory==null||inventory.Partial)return;await ExecuteCleanup(inventory.Items.Where(x=>x.Risk==Risk.Low&&x.CanDelete&&x.Status=="待处理").ToList(),true);}
    private Task DeleteSelected(){grid.EndEdit();return ExecuteCleanup(inventory?.Items.Where(x=>selected.Contains(x.Path)&&x.CanDelete&&x.Status=="待处理").ToList()??new(),false);}
    private async Task ExecuteCleanup(List<Entry> items,bool lowOnly){
        if(busy||items.Count==0){if(!busy)MessageBox.Show(this,"没有符合条件的可删除项目。诊断和保护项不会被删除。");return;}
        if(!Confirm(items))return;
        BeginBusy(true);
        try{
            var p=new Progress<CleanProgress>(x=>status.Text=$"永久清理 {x.Done:N0}/{x.Total:N0} | {x.Path}");
            lastClean=await new Cleaner(rules).CleanAsync(items,lowOnly,p,cts!.Token);
            var results=lastClean.Lines.ToDictionary(x=>x.Path,StringComparer.OrdinalIgnoreCase);
            foreach(var item in items)if(results.TryGetValue(item.Path,out var line)){item.Status=line.Status;selected.Remove(item.Path);}
            ApplyFilter();
            var ok=lastClean.Lines.Where(x=>x.Status=="成功").ToList();
            status.Text=$"清理完成：成功 {ok.Count:N0} / {items.Count:N0}；逻辑大小 {GB(ok.Sum(x=>x.Logical))}；磁盘净变化 {GB(lastClean.Freed)}";
            var summary=string.Join("\r\n",lastClean.Lines.GroupBy(x=>(x.Category,x.Status)).Select(g=>$"{g.Key.Category} | {g.Key.Status} | {g.Count():N0} 项 | {GB(g.Sum(x=>x.Logical))}"));
            ShowText("清理报告",status.Text+"\r\n"+summary+"\r\n清理前："+GB(lastClean.Before)+"\r\n清理后："+GB(lastClean.After)+"\r\n"+string.Join("\r\n",lastClean.Lines.Where(x=>x.Status!="成功").Take(500).Select(x=>x.Path+" | "+x.Detail))+"\r\n完整逐文件报告可通过主界面另存。");
        }catch(Exception ex){MessageBox.Show(this,"清理任务异常（可能部分执行）："+ex.Message);}
        finally{EndBusy();}
    }
    private bool Confirm(List<Entry> items)
    {
        using var f=new Form{Text="确认永久删除（无法从回收站恢复）",Size=new Size(950,620),StartPosition=FormStartPosition.CenterParent,Padding=new Padding(12)};
        var header=new Label{Dock=DockStyle.Top,Height=75,Text=$"共 {items.Count:N0} 项；逻辑大小 {GB(items.Sum(x=>x.Bytes))}；已知分配 {GB(items.Sum(x=>x.Allocated??0))}。\r\n请检查完整路径。L2 文件可能是重要资料，确认已有备份。永久删除不会进入回收站。"};
        var list=new DataGridView{Dock=DockStyle.Fill,VirtualMode=true,ReadOnly=true,AllowUserToAddRows=false,RowHeadersVisible=false};
        foreach(var (n,w) in new[]{("路径",580),("MB",90),("风险",60),("原因",250)})list.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=n,Width=w});
        list.RowCount=items.Count;list.CellValueNeeded+=(_,e)=>{var x=items[e.RowIndex];e.Value=e.ColumnIndex switch{0=>x.Path,1=>MB(x.Bytes),2=>"L"+(int)x.Risk,_=>x.Reason};};
        var buttons=Flow();buttons.Dock=DockStyle.Bottom;buttons.Height=50;var check=new CheckBox{Text="我已确认路径与用途，接受永久删除",AutoSize=true};var yes=new Button{Text="永久删除",AutoSize=true,Enabled=false,DialogResult=DialogResult.OK};var no=new Button{Text="取消",AutoSize=true,DialogResult=DialogResult.Cancel};check.CheckedChanged+=(_,_)=>yes.Enabled=check.Checked;buttons.Controls.AddRange(new Control[]{check,no,yes});f.CancelButton=no;f.Controls.Add(list);f.Controls.Add(buttons);f.Controls.Add(header);return f.ShowDialog(this)==DialogResult.OK;
    }
    private void OpenDirectory(){try{if(pathBox.TextLength>0&&Path.GetDirectoryName(pathBox.Text) is string p&&Directory.Exists(p))Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message);}}
    private void ShowText(string title,string text){using var f=new Form{Text=title,Size=new Size(1050,650),StartPosition=FormStartPosition.CenterParent,Padding=new Padding(10)};var box=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Text=text,Font=new Font("Microsoft YaHei UI",10)};f.Controls.Add(box);f.ShowDialog(this);}
    private void DirectoryDialog(){
        if(inventory==null){MessageBox.Show(this,"请先扫描。");return;}
        using var f=new Form{Text="目录统计（双击目录筛选候选）",Size=new Size(1000,600),StartPosition=FormStartPosition.CenterParent};var tabs=new TabControl{Dock=DockStyle.Fill};
        var page=new TabPage("一级 / 二级目录");var g=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};foreach(string s in new[]{"目录","文件数","逻辑 GiB","已知分配 GiB","分配未知"})g.Columns.Add(s,s);
        foreach(var kv in inventory.Folders.OrderByDescending(x=>x.Value.Logical))g.Rows.Add(kv.Key,kv.Value.Files,kv.Value.Logical/1073741824.0,kv.Value.Allocated/1073741824.0,kv.Value.Unknown);
        g.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0){folder.Text=g.Rows[e.RowIndex].Cells[0].Value?.ToString()??"";f.Close();}};page.Controls.Add(g);tabs.TabPages.Add(page);
        var info=new TabPage("统计、ETL 和扫描异常");info.Controls.Add(new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Text=Reports.InventoryText(inventory)});tabs.TabPages.Add(info);f.Controls.Add(tabs);f.ShowDialog(this);
    }
    private async Task FindDuplicates(){
        if(busy)return;await ScanAsync(ScanMode.Duplicates);if(inventory==null||inventory.Partial)return;
        BeginBusy(true);try{var groups=await InventoryService.DuplicatesAsync(inventory,new Progress<string>(s=>status.Text=s),cts!.Token);var text=new StringBuilder($"仅同名同大小且 SHA-256 相同、不同文件 ID 的组：{groups.Count:N0}。只诊断，不删除。\r\n");
            foreach(var g in groups){text.AppendLine($"SHA256 {g.Hash} | 每份 {MB(g.Entries[0].Bytes)} MiB | 多余副本逻辑估算 {MB(g.Entries[0].Bytes*(g.Entries.Count-1L))} MiB");foreach(var e in g.Entries)text.AppendLine(e.Path);}
            ShowText("重复文件内容校验",text.ToString());}
        catch(OperationCanceledException){status.Text="重复校验已停止";}catch(Exception ex){MessageBox.Show(this,ex.Message);}finally{EndBusy();}
    }
    private string? ChooseFile(string name,string filter){
        using var d=new SaveFileDialog{FileName=name,Filter=filter,InitialDirectory=lastExternalFolder??(Directory.Exists(@"D:\")?@"D:\":Environment.CurrentDirectory)};
        if(d.ShowDialog(this)!=DialogResult.OK)return null;
        if(Path.GetPathRoot(d.FileName)?.Equals(@"C:\",StringComparison.OrdinalIgnoreCase)==true&&MessageBox.Show(this,"文件将保存在 C 盘，确认继续？","空间提示",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return null;
        lastExternalFolder=Path.GetDirectoryName(d.FileName);return d.FileName;
    }
    private async Task SaveData(string name,string filter,Action<string> save){
        var p=ChooseFile(name,filter);if(p==null)return;BeginBusy(false);try{await Task.Run(()=>save(p));status.Text="已保存："+p;}catch(Exception ex){MessageBox.Show(this,ex.Message);}finally{EndBusy();}
    }
    private Task SaveSnapshot()=>inventory==null?Task.CompletedTask:SaveData("DiskCleaner-snapshot.json","JSON|*.json",p=>Reports.Save(p,Reports.Make(inventory)));
    private Task Export()=>inventory==null?Task.CompletedTask:SaveData("DiskCleaner-scan.csv","CSV|*.csv",p=>Reports.Export(p,inventory));
    private Task SaveCleanupReport()=>SaveData("DiskCleaner-cleanup.json","JSON|*.json",p=>Reports.Save(p,new{Files=lastClean,SystemCommands=toolReports}));
    private async Task CompareSnapshot(){if(inventory==null){MessageBox.Show(this,"请先运行全盘扫描。");return;}using var d=new OpenFileDialog{Filter="JSON|*.json"};if(d.ShowDialog(this)!=DialogResult.OK)return;BeginBusy(false);try{var text=await Task.Run(()=>Reports.Compare(inventory,Reports.Load(d.FileName)));ShowText("空间变化比较",text);}catch(Exception ex){MessageBox.Show(this,ex.Message);}finally{EndBusy();}}
    private void RememberRules(string path){selected.Clear();grid.Invalidate();UpdateSelection();try{File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"rules-location.txt"),path);}catch(Exception ex){MessageBox.Show(this,"规则本次已加载，但无法保存下次启动位置："+ex.Message);}}
    private void RulesDialog(){
        using var f=new Form{Text="规则配置（自定义仅诊断）",Size=new Size(1000,650),StartPosition=FormStartPosition.CenterParent};var text=new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,Text=JsonSerializer.Serialize(rules.Rules,new JsonSerializerOptions{WriteIndented=true})};var panel=Flow();panel.Dock=DockStyle.Bottom;panel.Height=45;
        var save=new Button{Text="保存并启用规则 JSON",AutoSize=true};var load=new Button{Text="加载规则 JSON",AutoSize=true};
        save.Click+=(_,_)=>{try{JsonSerializer.Deserialize<List<Rule>>(text.Text);var p=ChooseFile("DiskCleaner-rules.json","JSON|*.json");if(p==null)return;File.WriteAllText(p,text.Text,new UTF8Encoding(false));configPath=p;rules=new RuleEngine(p);RememberRules(p);MessageBox.Show(f,"下次扫描生效。自定义规则只能诊断；内置规则不能降低保护条件。");}catch(Exception ex){MessageBox.Show(f,ex.Message);}};
        load.Click+=(_,_)=>{using var d=new OpenFileDialog{Filter="JSON|*.json"};if(d.ShowDialog(f)!=DialogResult.OK)return;try{var s=File.ReadAllText(d.FileName);JsonSerializer.Deserialize<List<Rule>>(s);text.Text=s;configPath=d.FileName;rules=new RuleEngine(configPath);RememberRules(configPath);}catch(Exception ex){MessageBox.Show(f,ex.Message);}};
        panel.Controls.AddRange(new Control[]{save,load});f.Controls.Add(text);f.Controls.Add(panel);f.ShowDialog(this);
    }
    private async Task RunTool(Func<Task<CommandResult>> run,string title){if(busy)return;BeginBusy(false);status.Text=title+" 正在运行（系统工具）...";try{long before=new DriveInfo(@"C:\").TotalFreeSpace;var r=await run();toolReports.Add(r);long after=new DriveInfo(@"C:\").TotalFreeSpace;ShowText(title,$"{r.Command}\r\n退出码：{r.ExitCode}\r\nC盘空闲净变化：{GB(after-before)}\r\n{r.Output}");}catch(Exception ex){MessageBox.Show(this,ex.Message);}finally{EndBusy();}}
    private async Task SystemAnalysis(){if(busy)return;BeginBusy(false);try{var sb=new StringBuilder();foreach(var run in new Func<Task<CommandResult>>[]{SystemTools.Allocation,SystemTools.Ntfs,SystemTools.ShadowStorage,SystemTools.Shadows,SystemTools.AnalyzeComponents}){status.Text="查询系统空间（可能需要管理员权限）...";try{var r=await run();toolReports.Add(r);sb.AppendLine(r.Command+" | Exit "+r.ExitCode+"\r\n"+r.Output);}catch(Exception ex){sb.AppendLine(ex.Message);}}ShowText("系统空间对账：NTFS / VSS / WinSxS",sb.ToString());}finally{EndBusy();}}
    private void SystemDialog(){
        if(!SystemTools.IsAdmin()){MessageBox.Show(this,"该功能需要管理员权限。请退出后以管理员身份运行。");return;}
        using var f=new Form{Text="系统专项维护（独立确认）",Size=new Size(650,300),StartPosition=FormStartPosition.CenterParent};var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16)};
        var dism=new Button{Text="DISM 组件清理（不使用 ResetBase）",AutoSize=true};var vss=new Button{Text="查看卷影副本并选择删除",AutoSize=true};var driver=new Button{Text="历史驱动调查（不直接删除）",AutoSize=true};panel.Controls.AddRange(new Control[]{dism,vss,driver,new Label{Text="系统维护不会纳入一键安全清理。\r\n不关闭 Windows Update、系统保护或修改权限。",AutoSize=true}});
        dism.Click+=(_,_)=>{if(MessageBox.Show(f,"执行 Windows 官方组件清理？可能耗时较长，不保证可释放容量。","独立确认",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes){f.Close();_=RunTool(SystemTools.CleanComponents,"DISM 组件清理");}};
        vss.Click+=(_,_)=>{f.Close();_=ShadowDialog();};driver.Click+=(_,_)=>{f.Close();_=RunTool(SystemTools.DriverInventory,"驱动调查");};f.Controls.Add(panel);f.ShowDialog(this);
    }
    private async Task ShadowDialog(){
        if(busy)return;BeginBusy(false);
        try{var r=await SystemTools.Shadows();toolReports.Add(r);ShowText("当前 C 盘卷影副本（只读）",r.Output);if(r.ExitCode!=0)return;
            var ids=System.Text.RegularExpressions.Regex.Matches(r.Output,@"\{[0-9a-fA-F-]{36}\}").Select(x=>x.Value).Distinct().ToArray();
            using var f=new Form{Text="指定卷影副本 ID（不接受全部删除）",Size=new Size(600,210),StartPosition=FormStartPosition.CenterParent};var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown};var input=new TextBox{Width=530,PlaceholderText="粘贴上一步报告中的 Shadow Copy ID（不是 Set ID）"};var ok=new Button{Text="继续",AutoSize=true,DialogResult=DialogResult.OK};panel.Controls.Add(new Label{Text="请核对 ID。删除后该快照恢复能力将丧失。",AutoSize=true});panel.Controls.Add(input);panel.Controls.Add(ok);f.Controls.Add(panel);if(f.ShowDialog(this)!=DialogResult.OK||!Guid.TryParse(input.Text,out var id)||!ids.Any(x=>Guid.TryParse(x,out var g)&&g==id))return;
            if(MessageBox.Show(this,"永久删除该指定卷影副本？\r\n"+id.ToString("B"),"恢复能力损失",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            var result=await SystemTools.DeleteShadow(id);toolReports.Add(result);ShowText("卷影副本操作结果",result.Command+"\r\nExit "+result.ExitCode+"\r\n"+result.Output);
        }catch(Exception ex){MessageBox.Show(this,ex.Message);}finally{EndBusy();}
    }
}
