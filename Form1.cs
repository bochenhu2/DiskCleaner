
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

namespace DiskCleaner;

public partial class Form1 : Form
{
    private Label diskInfoLabel = new();
    private Label usageLabel = new();
    private ProgressBar diskProgressBar = new();

    public Form1()
    {
        InitializeComponent();
        InitUI();
        RefreshDiskInfo();
    }

    private void InitUI()
    {
        Text = "C盘空间管家 V1.0";
        ClientSize = new Size(640, 360);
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
    }

    private void RefreshDiskInfo()
    {
        try
        {
            DriveInfo drive = new DriveInfo("C:");

            double total = drive.TotalSize;
            double free = drive.AvailableFreeSpace;
            double used = total - free;
            double usage = used / total * 100;

            double gb = 1024.0 * 1024 * 1024;

            diskInfoLabel.Text =
                $"C盘剩余空间：{free / gb:F2} GB / {total / gb:F2} GB";

            diskProgressBar.Value =
                Math.Clamp((int)usage, 0, 100);

            usageLabel.Text =
                $"已用空间：{used / gb:F2} GB    使用率：{usage:F1}%";

            usageLabel.ForeColor =
                usage >= 90 ? Color.Firebrick : Color.SeaGreen;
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
}
