using System.Collections.Generic;
using System.Linq;
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using DiskCleaner.Services;
using DiskCleaner.Models;

namespace DiskCleaner;

public partial class Form1 : Form
{
    private Label diskInfoLabel = new();
    private Label usageLabel = new();
    private ProgressBar diskProgressBar = new();
	private readonly DiskService diskService = new();
	private readonly ScanService scanService = new();
	private Button scanButton = new();
	private TextBox scanResultLabel = new();
	private readonly DiskAnalysisService diskAnalysisService = new();

	private Button analyzeButton = new();

	private Button cancelAnalysisButton = new();

	private CancellationTokenSource? analysisCts;

	private Button cleanupButton = new();

	private bool isCleaning = false;

    public Form1()
    {
        InitializeComponent();
        InitUI();
        RefreshDiskInfo();
    }

    private void InitUI()
    {
        Text = "C盘空间管家 V1.0";
        ClientSize = new Size(640, 630);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
		MinimizeBox = true;

		MinimumSize = new Size(660, 660);

        Label titleLabel = new()
        {
            Text = "C盘空间管家",
            Font = new Font("Microsoft YaHei UI", 22, FontStyle.Bold),
            Location = new Point(30, 25),
            AutoSize = true
        };

        diskInfoLabel.Location = new Point(30, 100);
        diskInfoLabel.Font = new Font("Microsoft YaHei UI", 12);
        diskInfoLabel.AutoSize = true;

        diskProgressBar.Location = new Point(30, 150);
        diskProgressBar.Size = new Size(580, 25);
        diskProgressBar.Maximum = 100;

        usageLabel.Location = new Point(30, 190);
        usageLabel.Font = new Font("Microsoft YaHei UI", 11);
        usageLabel.AutoSize = true;

        Button refreshButton = new()
        {
            Text = "刷新磁盘信息",
            Location = new Point(30, 250),
            Size = new Size(180, 45),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft YaHei UI", 11)
        };

        refreshButton.Click += (sender, e) => RefreshDiskInfo();

        Controls.AddRange(new Control[]
        {
            titleLabel,
            diskInfoLabel,
            diskProgressBar,
            usageLabel,
            refreshButton
        });
		
		
		

		// Scan button
		scanButton.Text = "开始扫描";
		scanButton.Location = new Point(230, 250);
		scanButton.Size = new Size(180, 45);
		scanButton.BackColor = Color.FromArgb(37, 99, 235);
		scanButton.ForeColor = Color.White;
		scanButton.FlatStyle = FlatStyle.Flat;
		scanButton.Font = new Font("Microsoft YaHei UI", 11);

		scanButton.Click += async (sender, e) =>
			await StartScanAsync();

		// Scan result textbox
		scanResultLabel.Location = new Point(30, 320);
		scanResultLabel.Size = new Size(580, 280);
		scanResultLabel.Font = new Font("Microsoft YaHei UI", 11);

		scanResultLabel.Multiline = true;
		scanResultLabel.ReadOnly = true;
		scanResultLabel.ScrollBars = ScrollBars.Vertical;
		scanResultLabel.BackColor = Color.White;
		scanResultLabel.BorderStyle = BorderStyle.FixedSingle;

		scanResultLabel.Text =
			"点击开始扫描，检测可清理文件。";

		Controls.Add(scanButton);
		Controls.Add(scanResultLabel);
		
		
		
		analyzeButton.Text = "空间分析";
		analyzeButton.Location = new Point(430, 250);
		analyzeButton.Size = new Size(180, 45);
		analyzeButton.BackColor = Color.FromArgb(16, 130, 90);
		analyzeButton.ForeColor = Color.White;
		analyzeButton.FlatStyle = FlatStyle.Flat;
		analyzeButton.Font = new Font("Microsoft YaHei UI", 11);

		analyzeButton.Click += async (sender, e) =>
			await StartAnalysisAsync();

		cancelAnalysisButton.Text = "取消分析";
		cancelAnalysisButton.Location = new Point(430, 250);
		cancelAnalysisButton.Size = new Size(180, 45);
		cancelAnalysisButton.BackColor = Color.Firebrick;
		cancelAnalysisButton.ForeColor = Color.White;
		cancelAnalysisButton.FlatStyle = FlatStyle.Flat;
		cancelAnalysisButton.Font = new Font("Microsoft YaHei UI", 11);
		cancelAnalysisButton.Visible = false;

		cancelAnalysisButton.Click += (sender, e) =>
			analysisCts?.Cancel();

		Controls.Add(analyzeButton);
		Controls.Add(cancelAnalysisButton);

		diskProgressBar.Anchor =
			AnchorStyles.Top |
			AnchorStyles.Left |
			AnchorStyles.Right;

		scanResultLabel.Anchor =
			AnchorStyles.Top |
			AnchorStyles.Bottom |
			AnchorStyles.Left |
			AnchorStyles.Right;
			
		
		cleanupButton.Text = "安全清理";

		cleanupButton.Location = new Point(
			scanResultLabel.Left,
			scanResultLabel.Top);

		cleanupButton.Size = new Size(180, 45);

		cleanupButton.BackColor =
			Color.FromArgb(230, 126, 34);

		cleanupButton.ForeColor = Color.White;

		cleanupButton.FlatStyle = FlatStyle.Flat;

		cleanupButton.Font =
			new Font("Microsoft YaHei UI", 11);

		cleanupButton.Click += async (sender, e) =>
			await StartCleanupAsync();

		scanResultLabel.Top += 60;
		scanResultLabel.Height -= 60;

		Controls.Add(cleanupButton);
		
		FormClosing += (sender, e) =>
		{
			if (isCleaning)
			{
				e.Cancel = true;

				MessageBox.Show(
					"清理任务尚未结束，请等待任务完成。",
					"提示");
			}
		};

    }


	private void RefreshDiskInfo()
	{
		try
		{
			var status = diskService.GetDiskStatus();

			diskInfoLabel.Text =
				$"C盘剩余空间：{status.FreeGB:F2} GB / {status.TotalGB:F2} GB";

			diskProgressBar.Value =
				Math.Clamp((int)status.UsagePercent, 0, 100);

			usageLabel.Text =
				$"已用空间：{status.UsedGB:F2} GB    " +
				$"使用率：{status.UsagePercent:F1}%";

			usageLabel.ForeColor =
				status.UsagePercent >= 90
					? Color.Firebrick
					: Color.SeaGreen;
		}
		catch (Exception ex)
		{
			MessageBox.Show(
				"读取磁盘信息失败：" + ex.Message,
				"错误",
				MessageBoxButtons.OK,
				MessageBoxIcon.Error
			);
		}
	}


	private async Task StartScanAsync()
	{
		scanButton.Enabled = false;
		analyzeButton.Enabled = false;
		cleanupButton.Enabled = false;
		scanButton.Text = "正在扫描...";
		scanResultLabel.Text = "正在检测临时文件，请稍候...";

		try
		{
			var results = await scanService.ScanAsync();

			long totalBytes = 0;
			long totalFiles = 0;
			long totalSkipped = 0;

			var output = new System.Text.StringBuilder();

			foreach (var result in results)
			{
				output.AppendLine(
					$"{result.Category}：{result.TotalMB:F2} MB" +
					$"（{result.FileCount} 个文件）");

				totalBytes += result.TotalBytes;
				totalFiles += result.FileCount;
				totalSkipped += result.SkippedCount;
			}

			output.AppendLine();
			output.AppendLine(
				$"候选文件大小：{totalBytes / 1073741824.0:F2} GB");

			output.AppendLine($"候选文件：{totalFiles} 个");
			output.AppendLine($"跳过项目：{totalSkipped} 个");

			scanResultLabel.Text = output.ToString();
		}
		catch (Exception ex)
		{
			scanResultLabel.Text = "扫描失败：" + ex.Message;
		}
		finally
		{
			scanButton.Enabled = true;
			analyzeButton.Enabled = true;
			cleanupButton.Enabled = true;
			scanButton.Text = "重新扫描";
		}
	}
	
	private async Task StartAnalysisAsync()
	{
		if (analysisCts != null)
			return;

		analysisCts = new CancellationTokenSource();

		analyzeButton.Visible = false;
		cancelAnalysisButton.Visible = true;
		scanButton.Enabled = false;
		cleanupButton.Enabled = false;

		scanResultLabel.Text =
			"正在分析 C 盘，请稍候...";

		var progress = new Progress<string>(message =>
		{
			if (analysisCts != null)
			{
				scanResultLabel.Text = message;
			}
		});

		try
		{
			var result = await diskAnalysisService.AnalyzeAsync(
				progress,
				analysisCts.Token);

			var output = new System.Text.StringBuilder();

			output.AppendLine("===== C盘空间分析报告 =====");
			output.AppendLine();

			output.AppendLine(
				$"扫描耗时：{result.ElapsedSeconds:F1} 秒");

			output.AppendLine(
				$"扫描文件：{result.TotalFiles:N0} 个");

			output.AppendLine(
				$"扫描文件大小：{result.TotalScannedGB:F2} GB");

			output.AppendLine(
				$"跳过项目：{result.SkippedCount:N0} 个");

			output.AppendLine();
			output.AppendLine("===== 一级目录占用排行 =====");
			output.AppendLine();

			int rank = 1;

			foreach (var directory in result.Directories)
			{
				output.AppendLine(
					$"{rank++}. {directory.Name}");

				output.AppendLine(
					$"    {directory.TotalGB:F2} GB" +
					$"    ({directory.FileCount:N0} 个文件)");

				if (directory.SkippedCount > 0)
				{
					output.AppendLine(
						$"    跳过：{directory.SkippedCount} 项");
				}
			}

			output.AppendLine();
			output.AppendLine("===== 大文件 TOP 50 =====");
			output.AppendLine();

			rank = 1;

			foreach (var file in result.LargeFiles)
			{
				output.AppendLine(
					$"{rank++}. {file.SizeGB:F2} GB");

				output.AppendLine(
					$"    {file.FullPath}");

				output.AppendLine();
			}

			scanResultLabel.Text = output.ToString();

			scanResultLabel.SelectionStart = 0;
			scanResultLabel.ScrollToCaret();
		}
		catch (OperationCanceledException)
		{
			scanResultLabel.Text = "磁盘分析已取消。";
		}
		catch (Exception ex)
		{
			scanResultLabel.Text =
				"磁盘分析失败：" + ex.Message;
		}
		finally
		{
			analysisCts.Dispose();
			analysisCts = null;

			analyzeButton.Visible = true;
			cancelAnalysisButton.Visible = false;
			scanButton.Enabled = true;
			cleanupButton.Enabled = true;
		}
	}


    private async Task StartCleanupAsync()
    {
        if (isCleaning || analysisCts != null || !scanButton.Enabled)
            return;

        var policies = SelectCleanupPolicies();
        if (policies.Count == 0) return;

        isCleaning = true;
        cleanupButton.Enabled = scanButton.Enabled = analyzeButton.Enabled = false;
        try
        {
            var batches = new List<(CleanupPolicy Policy, CleanupService Service, List<CleanupCandidate> Files)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var preview = new System.Text.StringBuilder();
            var errors = new System.Text.StringBuilder();
            long bytes = 0, count = 0;
            foreach (var policy in policies)
            {
                scanResultLabel.Text = $"正在扫描：{policy.Name}";
                try
                {
                    var service = new CleanupService(policy.Type);
                    var files = await service.PreviewAsync();
                    files = files.Where(f => seen.Add(f.FullPath)).ToList();
                    batches.Add((policy, service, files));
                    long size = files.Sum(f => f.SizeBytes);
                    bytes += size;
                    count += files.Count;
                    preview.AppendLine($"{policy.Name}：{files.Count:N0} 个，{size / 1048576.0:F2} MB");
                    preview.AppendLine($"范围：{policy.RootPath}；至少 {policy.MinimumAgeDays} 天未修改");
                }
                catch (Exception ex)
                {
                    errors.AppendLine($"{policy.Name} 扫描失败：{ex.Message}");
                }
            }
            scanResultLabel.Text = preview.ToString() + errors.ToString();
            if (count == 0)
            {
                scanResultLabel.AppendText("\r\n没有发现符合条件的文件。");
                return;
            }

            using var dialog = new Form { Text = "批量清理预览", ClientSize = new Size(760, 480), StartPosition = FormStartPosition.CenterParent, MinimizeBox = false };
            var details = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, MaxLength = int.MaxValue };
            var text = new System.Text.StringBuilder();
            text.AppendLine($"候选文件：{count:N0} 个，逻辑大小：{bytes / 1048576.0:F2} MB");
            text.AppendLine("请保存工作并关闭相关应用（包括后台浏览器及游戏）。");
            text.AppendLine("确认后永久删除，不进入回收站。缓存可能重新生成。");
            text.AppendLine(preview.ToString());
            text.AppendLine(errors.ToString());
            foreach (var batch in batches)
            {
                text.AppendLine($"===== {batch.Policy.Name} =====");
                foreach (var file in batch.Files) text.AppendLine(file.FullPath);
            }
            details.Text = text.ToString();
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "取消", Width = 120, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = "确认永久清理", Width = 150, DialogResult = DialogResult.OK };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            dialog.Controls.Add(details);
            dialog.Controls.Add(buttons);
            dialog.CancelButton = cancel;
            dialog.ActiveControl = cancel;
            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                scanResultLabel.AppendText("\r\n已取消，未删除文件。");
                return;
            }

            long before = new DriveInfo(@"C:\").TotalFreeSpace;
            long deleted = 0, deletedBytes = 0, skipped = 0, failed = 0, unknown = 0;
            var report = new System.Text.StringBuilder();
            foreach (var batch in batches)
            {
                if (batch.Files.Count == 0) continue;
                scanResultLabel.Text = $"正在清理：{batch.Policy.Name}";
                try
                {
                    var result = await batch.Service.CleanAsync(batch.Files);
                    deleted += result.DeletedFiles;
                    deletedBytes += result.DeletedBytes;
                    skipped += result.SkippedFiles;
                    failed += result.FailedFiles;
                    report.AppendLine($"{batch.Policy.Name}：删除 {result.DeletedFiles:N0} 个，{result.DeletedMB:F2} MB；跳过 {result.SkippedFiles}，失败 {result.FailedFiles}");
                }
                catch (Exception ex)
                {
                    unknown += batch.Files.Count;
                    report.AppendLine($"{batch.Policy.Name}：任务异常，结果未确认：{ex.Message}");
                }
            }
            long after = new DriveInfo(@"C:\").TotalFreeSpace;
            scanResultLabel.Text = $"===== 批量清理结果 =====\r\n成功删除：{deleted:N0} 个\r\n删除逻辑大小：{deletedBytes / 1048576.0:F2} MB\r\n跳过：{skipped:N0}；失败：{failed:N0}；结果未确认：{unknown:N0}\r\n清理前剩余：{before / 1073741824.0:F2} GB\r\n清理后剩余：{after / 1073741824.0:F2} GB\r\n实际剩余空间变化：{(after-before)/1048576.0:+0.00;-0.00;0.00} MB\r\n\r\n" + report.ToString() + errors.ToString();
            scanResultLabel.SelectionStart = 0;
            scanResultLabel.ScrollToCaret();
        }
        catch (Exception ex)
        {
            scanResultLabel.Text = "批量清理任务异常（可能已部分执行）：" + ex.Message;
        }
        finally
        {
            isCleaning = false;
            cleanupButton.Enabled = scanButton.Enabled = analyzeButton.Enabled = true;
            RefreshDiskInfo();
        }
    }

    private List<CleanupPolicy> SelectCleanupPolicies()
    {
        var policies = CleanupPolicyProvider.GetPolicies();
        using var dialog = new Form { Text = "选择安全清理项目", ClientSize = new Size(480, 440), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
        var label = new Label { Text = "勾选需要清理的类别（仅白名单）", Location = new Point(20, 15), AutoSize = true };
        var list = new CheckedListBox { Location = new Point(20, 80), Size = new Size(440, 290), CheckOnClick = true, Font = new Font("Microsoft YaHei UI", 11) };
        foreach (var policy in policies) list.Items.Add(policy.Name, false);
        var all = new Button { Text = "全选", Location = new Point(20, 40), Size = new Size(100, 32) };
        var none = new Button { Text = "取消全选", Location = new Point(130, 40), Size = new Size(110, 32) };
        all.Click += (_, _) => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, true); };
        none.Click += (_, _) => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false); };
        var ok = new Button { Text = "扫描所选项目", Location = new Point(160, 390), Size = new Size(150, 35) };
        ok.Click += (_, _) => { if (list.CheckedIndices.Count == 0) MessageBox.Show(dialog, "请至少选择一项。"); else dialog.DialogResult = DialogResult.OK; };
        var cancel = new Button { Text = "取消", Location = new Point(330, 390), Size = new Size(130, 35), DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange(new Control[] { label, list, all, none, ok, cancel });
        dialog.CancelButton = cancel;
        if (dialog.ShowDialog(this) != DialogResult.OK) return new List<CleanupPolicy>();
        return list.CheckedIndices.Cast<int>().Select(i => policies[i]).ToList();
    }

}
