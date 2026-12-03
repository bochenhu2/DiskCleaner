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
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;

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
			scanButton.Text = "重新扫描";
		}
	}
}
