using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using DiskCleaner.Services;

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
	private readonly CleanupService cleanupService = new();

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
		if (isCleaning || analysisCts != null
			|| !scanButton.Enabled)
			return;

		isCleaning = true;

		cleanupButton.Enabled = false;
		scanButton.Enabled = false;
		analyzeButton.Enabled = false;

		try
		{
			scanResultLabel.Text =
				"正在检查可清理文件，请稍候...";

			var candidates =
				await cleanupService.PreviewAsync();

			long totalBytes = 0;

			foreach (var candidate in candidates)
			{
				totalBytes += candidate.SizeBytes;
			}

			double totalMB = totalBytes / 1048576.0;

			if (candidates.Count == 0)
			{
				scanResultLabel.Text =
					"没有发现符合清理条件的文件。";

				return;
			}

			var preview = new System.Text.StringBuilder();

			preview.AppendLine("===== 安全清理预览 =====");
			preview.AppendLine();
			preview.AppendLine("范围：当前用户临时目录");
			preview.AppendLine("条件：至少七天未修改");
			preview.AppendLine(
				$"候选文件：{candidates.Count:N0} 个");
			preview.AppendLine(
				$"候选大小：{totalMB:F2} MB");
			preview.AppendLine();

			foreach (var candidate in candidates)
			{
				preview.AppendLine(candidate.FullPath);
			}

			scanResultLabel.Text = preview.ToString();

			var confirm = MessageBox.Show(
				$"发现 {candidates.Count:N0} 个候选文件。\n" +
				$"文件总大小：{totalMB:F2} MB\n\n" +
				"仅清理当前用户临时目录中的旧文件。\n" +
				"文件将被永久删除，不进入回收站。\n\n" +
				"是否确认执行清理？",
				"确认安全清理",
				MessageBoxButtons.YesNo,
				MessageBoxIcon.Warning,
				MessageBoxDefaultButton.Button2);

			if (confirm != DialogResult.Yes)
			{
				scanResultLabel.Text =
					"用户已取消清理，未删除任何文件。";

				return;
			}

			long freeBefore =
				new DriveInfo(@"C:\").TotalFreeSpace;

			scanResultLabel.Text =
				"正在清理，请勿关闭软件...";

			var result =
				await cleanupService.CleanAsync(candidates);

			long freeAfter =
				new DriveInfo(@"C:\").TotalFreeSpace;

			double freeChangeMB =
				(freeAfter - freeBefore) / 1048576.0;

			var output = new System.Text.StringBuilder();

			output.AppendLine("===== 清理完成 =====");
			output.AppendLine();

			output.AppendLine(
				$"成功删除：{result.DeletedFiles:N0} 个文件");

			output.AppendLine(
				$"删除文件大小：{result.DeletedMB:F2} MB");

			output.AppendLine(
				$"跳过文件：{result.SkippedFiles:N0} 个");

			output.AppendLine(
				$"失败文件：{result.FailedFiles:N0} 个");

			output.AppendLine();

			output.AppendLine(
				$"清理前剩余空间：{freeBefore / 1073741824.0:F2} GB");

			output.AppendLine(
				$"清理后剩余空间：{freeAfter / 1073741824.0:F2} GB");

			output.AppendLine(
				$"磁盘剩余空间变化：{freeChangeMB:+0.00;-0.00;0.00} MB");

			scanResultLabel.Text = output.ToString();

			scanResultLabel.SelectionStart = 0;
			scanResultLabel.ScrollToCaret();
		}
		catch (Exception ex)
		{
			scanResultLabel.Text =
				"清理任务异常：" + ex.Message;
		}
		finally
		{
			isCleaning = false;

			cleanupButton.Enabled = true;
			scanButton.Enabled = true;
			analyzeButton.Enabled = true;
		}
	}

}
