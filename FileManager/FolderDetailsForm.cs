using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace FileManager
{
    public class FolderDetailsForm : Form
    {
        private Chart chart;
        private string folderPath;

        public FolderDetailsForm(string folderPath)
        {
            this.folderPath = folderPath;
            Text = $"Folder Analysis - {Path.GetFileName(folderPath)}";
            Width = 800;
            Height = 600;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = System.Drawing.Color.White;
            InitializeComponents();
            LoadDataAndRenderChart();
        }

        private void InitializeComponents()
        {
            // Create main panel with padding
            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10),
                BackColor = System.Drawing.Color.White
            };

            chart = new Chart
            {
                Dock = DockStyle.Fill,
                BackColor = System.Drawing.Color.White,
                BorderlineColor = System.Drawing.Color.DarkGray,
                BorderlineWidth = 1,
                BorderlineDashStyle = ChartDashStyle.Solid
            };

            // Configure chart area
            var area = new ChartArea("MainArea")
            {
                BackColor = System.Drawing.Color.White,
                BorderColor = System.Drawing.Color.LightGray,
                BorderWidth = 1
            };
            chart.ChartAreas.Add(area);

            // Configure legend
            var legend = new Legend("MainLegend")
            {
                Docking = Docking.Right,
                BackColor = System.Drawing.Color.White,
                Font = new System.Drawing.Font("Segoe UI", 9),
                BorderColor = System.Drawing.Color.LightGray
            };
            chart.Legends.Add(legend);

            mainPanel.Controls.Add(chart);
            Controls.Add(mainPanel);
        }

        private void LoadDataAndRenderChart()
        {
            int folderCount = 0;
            int fileCount = 0;
            long totalSize = 0;
            
            try
            {
                folderCount = Directory.GetDirectories(folderPath, "*", SearchOption.TopDirectoryOnly).Length;
                var files = Directory.GetFiles(folderPath, "*", SearchOption.TopDirectoryOnly);
                fileCount = files.Length;
                totalSize = files.Sum(f => new FileInfo(f).Length);
            }
            catch
            {
                // Access denied or other IO errors - keep counts as 0 or partial
            }

            // Add title label
            var titleLabel = new Label
            {
                Text = $"Folder Analysis: {Path.GetFileName(folderPath)}",
                Font = new System.Drawing.Font("Segoe UI", 12, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.DarkBlue,
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = System.Drawing.Color.White
            };

            var summaryLabel = new Label
            {
                Text = $"Path: {folderPath}\nSubfolders: {folderCount} | Files: {fileCount} | Total Size: {FormatBytes(totalSize)}",
                Font = new System.Drawing.Font("Segoe UI", 9),
                Dock = DockStyle.Top,
                Height = 50,
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = System.Drawing.Color.LightBlue,
                Padding = new Padding(5)
            };

            chart.Series.Clear();
            
            // Only create chart if we have data
            if (folderCount > 0 || fileCount > 0)
            {
                var series = new Series("Contents")
                {
                    ChartType = SeriesChartType.Pie,
                    IsValueShownAsLabel = true,
                    Font = new System.Drawing.Font("Segoe UI", 9),
                    LabelForeColor = System.Drawing.Color.Black
                };

                // Add data points with colors
                var foldersPoint = series.Points.Add(folderCount);
                foldersPoint.Label = $"Folders\n{folderCount}";
                foldersPoint.Color = System.Drawing.Color.SkyBlue;
                foldersPoint.LegendText = $"Folders ({folderCount})";

                var filesPoint = series.Points.Add(fileCount);
                filesPoint.Label = $"Files\n{fileCount}";
                filesPoint.Color = System.Drawing.Color.LightGreen;
                filesPoint.LegendText = $"Files ({fileCount})";

                chart.Series.Add(series);

                // Set chart title
                chart.Titles.Clear();
                chart.Titles.Add(new Title
                {
                    Text = "Content Distribution",
                    Font = new System.Drawing.Font("Segoe UI", 11, System.Drawing.FontStyle.Bold),
                    ForeColor = System.Drawing.Color.DarkBlue
                });
            }
            else
            {
                // Show empty folder message
                var emptyLabel = new Label
                {
                    Text = "This folder appears to be empty or inaccessible.",
                    Font = new System.Drawing.Font("Segoe UI", 10),
                    ForeColor = System.Drawing.Color.Gray,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill
                };
                chart.Parent.Controls.Add(emptyLabel);
            }

            Controls.Add(summaryLabel);
            Controls.Add(titleLabel);
            titleLabel.BringToFront();
            summaryLabel.BringToFront();
        }

        private string FormatBytes(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }
    }
}