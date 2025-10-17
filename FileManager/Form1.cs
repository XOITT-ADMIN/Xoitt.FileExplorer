using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace FileManager
{
    public partial class Form1 : Form
    {
        private NotifyIcon trayIcon;
        private List<FileSystemWatcher> watchers = new();
        private ListView dashboardListView;
        private bool isInitializing = true;
        private Chart summaryChart;
        private SplitContainer mainSplitContainer;

        // Full-screen support
        private bool isFullScreen = false;
        private FormBorderStyle previousBorderStyle;
        private Rectangle previousBounds;
        private FormWindowState previousWindowState;

        public Form1()
        {
            // Register simple global exception handlers to surface crashes instead of letting the process silently exit.
            Application.ThreadException += (s, e) => {
                MessageBox.Show($"Unhandled UI thread exception:\n{e.Exception}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => {
                if (e.ExceptionObject is Exception ex)
                    MessageBox.Show($"Unhandled exception:\n{ex}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            InitializeComponent();
            this.Text = "FileManager - Dashboard";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Size = new Size(1000, 700);
            this.MinimumSize = new Size(800, 600);

            // Enable key preview so we can handle Esc / F11 for fullscreen toggling
            this.KeyPreview = true;
            this.KeyDown += Form1_KeyDown;

            // Start the app in full screen
            SetFullScreen(true);
        }

        private void Form1_KeyDown(object? sender, KeyEventArgs e)
        {
            // F11 toggles fullscreen. Esc exits fullscreen.
            if (e.KeyCode == Keys.F11)
            {
                SetFullScreen(!isFullScreen);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && isFullScreen)
            {
                SetFullScreen(false);
                e.Handled = true;
            }
        }

        private void SetFullScreen(bool enable)
        {
            if (enable == isFullScreen) return;

            if (enable)
            {
                // Save current state to restore later
                previousBorderStyle = this.FormBorderStyle;
                previousBounds = this.Bounds;
                previousWindowState = this.WindowState;

                // Make borderless and maximize to primary screen bounds
                this.FormBorderStyle = FormBorderStyle.None;
                this.TopMost = true;

                // Ensure we first set normal so bounds assignment works reliably on multi-monitor setups
                this.WindowState = FormWindowState.Normal;
                var screen = Screen.FromControl(this);
                this.Bounds = screen.Bounds;

                this.WindowState = FormWindowState.Maximized;
                isFullScreen = true;
            }
            else
            {
                // Restore previous window state
                this.TopMost = false;
                this.FormBorderStyle = previousBorderStyle;
                this.WindowState = previousWindowState;

                if (previousWindowState == FormWindowState.Normal)
                {
                    this.Bounds = previousBounds;
                }
                isFullScreen = false;
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            InitializeTrayIcon();
            InitializeDashboard();

            // Initialize watchers but don't enable them yet
            InitializeWatchers();

            // Set splitter distance after form is shown — set min sizes safely and clamp SplitterDistance
            this.Shown += (s, args) => {
                const int desiredPanel1Min = 200;
                const int desiredPanel2Min = 150;

                int width = mainSplitContainer.Width;

                // Ensure the panel minimums do not exceed the available width.
             
                int p1Min = Math.Min(desiredPanel1Min, Math.Max(0, width - 50));
                int p2Min = Math.Min(desiredPanel2Min, Math.Max(0, width - p1Min));

                // If still invalid (very small width), distribute into halves
                if (p1Min + p2Min > width)
                {
                    p1Min = Math.Max(0, width / 2 - 10);
                    p2Min = Math.Max(0, width - p1Min - 10);
                }

                mainSplitContainer.Panel1MinSize = p1Min;
                mainSplitContainer.Panel2MinSize = p2Min;

                int minSplitter = mainSplitContainer.Panel1MinSize;
                int maxSplitter = Math.Max(minSplitter, width - mainSplitContainer.Panel2MinSize);

                // Desired target: 60% width for left panel, but clamp to valid range
                int desiredSplitter = (int)(width * 0.6);
                int splitterDistance = Math.Clamp(desiredSplitter, minSplitter, maxSplitter);

                // As a last resort ensure value is valid
                if (splitterDistance < minSplitter) splitterDistance = minSplitter;
                if (splitterDistance > maxSplitter) splitterDistance = maxSplitter;

                mainSplitContainer.SplitterDistance = splitterDistance;

                // Ensure dashboard populated after layout
                UpdateDashboard();
            };

            // Enable file monitoring after dashboard is loaded and a delay
            var timer = new System.Windows.Forms.Timer();
            timer.Interval = 3000; // 3 seconds delay
            timer.Tick += (s, args) => {
                isInitializing = false;
                EnableFileWatchers(); // Enable watchers only after delay
                timer.Stop();
                timer.Dispose();
            };
            timer.Start();
        }

        private void InitializeTrayIcon()
        {
            // Create a custom icon for the tray
            var customIcon = CreateCustomTrayIcon();

            trayIcon = new NotifyIcon
            {
                Icon = customIcon ?? SystemIcons.Application,
                Visible = true,
                Text = "Office File Monitor - PPT, Excel, Word & PDF"
            };

            // Make tray icon clickable to show the main window (restore full screen)
            trayIcon.Click += (s, e) => {
                this.Show();
                SetFullScreen(true);
                this.BringToFront();
            };

            // Handle balloon tip click to show main window
            trayIcon.BalloonTipClicked += (s, e) => {
                this.Show();
                SetFullScreen(true);
                this.BringToFront();
            };

            // Add context menu to tray icon
            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Show FileManager", null, (s, e) => {
                this.Show();
                SetFullScreen(true);
                this.BringToFront();
            });

            // Proper separator (was a string "-" previously)
            contextMenu.Items.Add(new ToolStripSeparator());

            // Exit: ensure tray icon disposed and application exits
            contextMenu.Items.Add("Exit", null, (s, e) => {
                try
                {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                }
                catch { }
                // Ensure we exit; Application.Exit will trigger OnFormClosing with CloseReason.ApplicationExit so it won't be intercepted.
                Application.Exit();
            });
            trayIcon.ContextMenuStrip = contextMenu;
        }

        private Icon CreateCustomTrayIcon()
        {
            try
            {
                // Create a 16x16 bitmap for the tray icon
                var bitmap = new Bitmap(16, 16);
                using (var g = Graphics.FromImage(bitmap))
                {
                    // Clear background
                    g.Clear(Color.Transparent);

                    // Draw a colorful office document icon
                    var brush1 = new SolidBrush(Color.DodgerBlue);
                    var brush2 = new SolidBrush(Color.Orange);
                    var brush3 = new SolidBrush(Color.Green);
                    var brush4 = new SolidBrush(Color.Red);

                    // Draw document rectangles representing different file types
                    g.FillRectangle(brush1, 1, 1, 6, 8);  // Blue - Word
                    g.FillRectangle(brush2, 8, 1, 6, 8);  // Orange - PowerPoint  
                    g.FillRectangle(brush3, 1, 9, 6, 6);  // Green - Excel
                    g.FillRectangle(brush4, 8, 9, 6, 6);  // Red - PDF

                    // Add white borders
                    var pen = new Pen(Color.White, 1);
                    g.DrawRectangle(pen, 1, 1, 5, 7);
                    g.DrawRectangle(pen, 8, 1, 5, 7);
                    g.DrawRectangle(pen, 1, 9, 5, 5);
                    g.DrawRectangle(pen, 8, 9, 5, 5);

                    brush1.Dispose();
                    brush2.Dispose();
                    brush3.Dispose();
                    brush4.Dispose();
                    pen.Dispose();
                }

                // Convert bitmap to icon
                var iconHandle = bitmap.GetHicon();
                return Icon.FromHandle(iconHandle);
            }
            catch
            {
                // Fall back to system icon if creation fails
                return SystemIcons.Application;
            }
        }

        private void InitializeDashboard()
        {
            // Create a panel for better layout
            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };

            // Add toolbar for view options
            var toolbar = new ToolStrip
            {
                Dock = DockStyle.Top,
                BackColor = Color.LightBlue,
                Font = new Font("Segoe UI", 9),
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
                RenderMode = ToolStripRenderMode.System,
                GripStyle = ToolStripGripStyle.Hidden
            };
            // Ensure a valid non-zero height before adding to Controls
            toolbar.Height = 35;
            toolbar.MinimumSize = new Size(0, 35);

            // Add view buttons
            var detailsBtn = new ToolStripButton("📋 Details", null, (s, e) => dashboardListView.View = View.Details);
            var tilesBtn = new ToolStripButton("🏷️ Tiles", null, (s, e) => dashboardListView.View = View.Tile);
            var largeIconBtn = new ToolStripButton("🖼️ Large Icons", null, (s, e) => dashboardListView.View = View.LargeIcon);
            var listBtn = new ToolStripButton("📃 List", null, (s, e) => dashboardListView.View = View.List);

            toolbar.Items.AddRange(new ToolStripItem[] {
                new ToolStripLabel("View Mode: "),
                detailsBtn,
                tilesBtn,
                largeIconBtn,
                listBtn,
                new ToolStripSeparator(),
                new ToolStripLabel("💡 Double-click drive item to open folders")
            });

            // Add title label
            var titleLabel = new Label
            {
                Text = "📁 Office File Manager - PPT, Excel, Word & PDF Monitor 📊",
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.DarkBlue,
                Dock = DockStyle.Top,
                Height = 50,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.AliceBlue
            };

            // Create image list for drive icons
            var imageList = new ImageList
            {
                ImageSize = new Size(48, 48),
                ColorDepth = ColorDepth.Depth32Bit
            };

            // Add drive type icons (using system icons)
            imageList.Images.Add("HDD", SystemIcons.WinLogo.ToBitmap());
            imageList.Images.Add("USB", SystemIcons.Information.ToBitmap());
            imageList.Images.Add("Network", SystemIcons.Warning.ToBitmap());
            imageList.Images.Add("CD", SystemIcons.Question.ToBitmap());

            dashboardListView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,  // Use Details so columns are visible by default
                FullRowSelect = true,
                GridLines = true,
                Font = new Font("Segoe UI", 10),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                LargeImageList = imageList,
                SmallImageList = imageList
            };

            // Improved column headers
            dashboardListView.Columns.Add("📂 Drive/Volume", 260);
            dashboardListView.Columns.Add("💾 Total Size", 110);
            dashboardListView.Columns.Add("📊 Free Space", 110);
            dashboardListView.Columns.Add("📁 Folders", 90);
            dashboardListView.Columns.Add("📄 Office Files", 110);
            dashboardListView.Columns.Add("⚡ Status", 100);

            dashboardListView.ItemActivate += DashboardListView_ItemActivate;

            // Add status bar
            var statusBar = new StatusStrip
            {
                BackColor = Color.LightGray,
                Height = 25,
                AutoSize = false,
                Dock = DockStyle.Bottom
            };
            var statusLabel = new ToolStripStatusLabel("🟢 Ready - Monitoring PPT, Excel, Word & PDF files across all drives");
            statusBar.Items.Add(statusLabel);

            // Create a split container to show both list and chart
            // Note: do not set Panel1MinSize/Panel2MinSize here — these are applied when the form is shown
            mainSplitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                FixedPanel = FixedPanel.Panel2
            };

            // Add ListView to left panel
            mainSplitContainer.Panel1.Controls.Add(dashboardListView);

            // Add chart to right panel
            CreateSummaryChart(mainSplitContainer.Panel2);

            // Add controls in logical order for docking:
            // Top title -> Top toolbar -> Fill split container -> Bottom status bar
            mainPanel.SuspendLayout();
            mainPanel.Controls.Add(titleLabel);
            mainPanel.Controls.Add(toolbar);
            mainPanel.Controls.Add(mainSplitContainer);
            mainPanel.Controls.Add(statusBar);
            mainPanel.ResumeLayout();

            // Ensure proper z-order/visibility
            titleLabel.BringToFront();
            toolbar.BringToFront();
            statusBar.SendToBack();

            Controls.Add(mainPanel);
        }

        private void CreateSummaryChart(Control parent)
        {
            try
            {
                // Ensure parent is clean and visible (fixes case where panel2 remained empty)
                parent.Controls.Clear();
                parent.Padding = new Padding(0);
                parent.BackColor = Color.White;

                var chartPanel = new Panel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(5),
                    BackColor = Color.White
                };

                var chartTitle = new Label
                {
                    Text = "📊 Office Files Summary",
                    Font = new Font("Segoe UI", 12, FontStyle.Bold),
                    ForeColor = Color.DarkBlue,
                    Dock = DockStyle.Top,
                    Height = 30,
                    TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = Color.LightBlue
                };

                summaryChart = new Chart
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White
                };

                var area = new ChartArea("MainArea")
                {
                    BackColor = Color.White
                };
                summaryChart.ChartAreas.Add(area);

                var legend = new Legend("MainLegend")
                {   
                    Docking = Docking.Bottom,
                    BackColor = Color.White,
                    Font = new Font("Segoe UI", 9)
                };
                summaryChart.Legends.Add(legend);

                // Create series for file type distribution
                var series = new Series("FileTypes")
                {
                    ChartType = SeriesChartType.Doughnut,
                    IsValueShownAsLabel = true,
                    Font = new Font("Segoe UI", 9)
                };

                // Add initial points (one set only). Values will be updated by UpdateSummaryChart.
                series.Points.Add(new DataPoint { YValues = new double[] { 0 }, LegendText = "Word Documents", Color = Color.DodgerBlue, AxisLabel = "Word" });
                series.Points.Add(new DataPoint { YValues = new double[] { 0 }, LegendText = "Excel Spreadsheets", Color = Color.Green, AxisLabel = "Excel" });
                series.Points.Add(new DataPoint { YValues = new double[] { 0 }, LegendText = "PowerPoint Presentations", Color = Color.Orange, AxisLabel = "PowerPoint" });
                series.Points.Add(new DataPoint { YValues = new double[] { 0 }, LegendText = "PDF Documents", Color = Color.Red, AxisLabel = "PDF" });

                summaryChart.Series.Add(series);

                chartPanel.Controls.Add(summaryChart);
                chartPanel.Controls.Add(chartTitle);

                parent.Controls.Add(chartPanel);

                // Ensure panel2 isn't collapsed and refresh layout so chart becomes visible
                try
                {
                    mainSplitContainer.Panel2Collapsed = false;
                }
                catch { }

                parent.Refresh();

                // Populate the chart with real data asynchronously
                UpdateSummaryChart();
            }
            catch (System.IO.FileNotFoundException fnf) when (fnf.FileName?.Contains("System.Data.SqlClient", StringComparison.OrdinalIgnoreCase) == true)
            {
                // Defensive fallback: chart dependency missing — show a friendly placeholder instead of crashing the UI.
                parent.Controls.Clear();
                var fallback = new Label
                {
                    Text = "Charts unavailable — missing System.Data.SqlClient dependency.\nInstall the package 'System.Data.SqlClient' or remove chart usage.",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.DarkRed,
                    Padding = new Padding(10),
                    BackColor = Color.White
                };
                parent.Controls.Add(fallback);
            }
            catch (Exception)
            {
                // Any other chart-related error: show a lightweight placeholder to avoid crashing the UI.
                parent.Controls.Clear();
                var fallback = new Label
                {
                    Text = "Charts unavailable due to an internal error.",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    ForeColor = Color.DarkRed,
                    BackColor = Color.White
                };
                parent.Controls.Add(fallback);
            }
        }

        // Asynchronously count office files across ready drives and update the chart points.
        private async void UpdateSummaryChart()
        {
            if (summaryChart == null) return;

            // Map counters
            var totals = new Dictionary<string, int>
            {
                ["word"] = 0,
                ["excel"] = 0,
                ["ppt"] = 0,
                ["pdf"] = 0
            };

            string[] wordExt = { ".doc", ".docx" };
            string[] excelExt = { ".xls", ".xlsx" };
            string[] pptExt = { ".ppt", ".pptx" };
            string[] pdfExt = { ".pdf" };

            await Task.Run(() =>
            {
                foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
                {
                    // For each extension group enumerate files; catch and continue on access errors.
                    void CountGroup(string[] exts, string key)
                    {
                        foreach (var ext in exts)
                        {
                            try
                            {
                                // EnumerateFiles may throw for some folders; handle per-extension.
                                var files = Directory.EnumerateFiles(drive.Name, "*" + ext, SearchOption.AllDirectories);
                                foreach (var f in files)
                                {
                                    totals[key]++;
                                }
                            }
                            catch (UnauthorizedAccessException) { }
                            catch (PathTooLongException) { }
                            catch (IOException) { }
                            catch (Exception) { /* ignore other enumeration errors */ }
                        }
                    }

                    CountGroup(wordExt, "word");
                    CountGroup(excelExt, "excel");
                    CountGroup(pptExt, "ppt");
                    CountGroup(pdfExt, "pdf");
                }
            });

            // Marshal update to UI thread reliably and use BeginInvoke to avoid potential deadlocks.
            if (summaryChart.IsHandleCreated && summaryChart.InvokeRequired)
            {
                summaryChart.BeginInvoke(new Action(() => UpdateSummaryChartValues(totals)));
            }
            else
            {
                UpdateSummaryChartValues(totals);
            }
        }

        // Moved out as a normal method (not a local function) to avoid delegate signature/closure complexity.
        private void UpdateSummaryChartValues(Dictionary<string, int> map)
        {
            if (summaryChart == null || map == null) return;

            var series = summaryChart.Series.FirstOrDefault(s => s.Name == "FileTypes");

            // If the expected series is missing, recreate it in a known good state.
            if (series == null)
            {
                series = new Series("FileTypes")
                {
                    ChartType = SeriesChartType.Doughnut,
                    IsValueShownAsLabel = true,
                    Font = new Font("Segoe UI", 9)
                };

                series.Points.AddXY("Word", map.GetValueOrDefault("word"));
                series.Points.AddXY("Excel", map.GetValueOrDefault("excel"));
                series.Points.AddXY("PowerPoint", map.GetValueOrDefault("ppt"));
                series.Points.AddXY("PDF", map.GetValueOrDefault("pdf"));

                summaryChart.Series.Clear();
                summaryChart.Series.Add(series);
            }
            else
            {
                // Ensure we have exactly 4 points in the expected order.
                if (series.Points.Count != 4)
                {
                    series.Points.Clear();
                    series.Points.AddXY("Word", map.GetValueOrDefault("word"));
                    series.Points.AddXY("Excel", map.GetValueOrDefault("excel"));
                    series.Points.AddXY("PowerPoint", map.GetValueOrDefault("ppt"));
                    series.Points.AddXY("PDF", map.GetValueOrDefault("pdf"));
                }
                else
                {
                    // Use SetValueY which is more explicit and robust than manipulating YValues array directly.
                    series.Points[0].SetValueY(map.GetValueOrDefault("word"));
                    series.Points[1].SetValueY(map.GetValueOrDefault("excel"));
                    series.Points[2].SetValueY(map.GetValueOrDefault("ppt"));
                    series.Points[3].SetValueY(map.GetValueOrDefault("pdf"));
                }
            }

            // Ensure labels show numeric values and refresh the control.
            foreach (var pt in series.Points)
            {
                var val = pt.YValues.Length > 0 ? (int)Math.Round(pt.YValues[0]) : 0;
                pt.Label = val.ToString();
            }

            // Force the chart to update/redraw.
            try
            {
                summaryChart.Update();
                summaryChart.Invalidate();
                summaryChart.Refresh();
            }
            catch
            {
                // Swallow any chart refresh errors to avoid crashing UI.
            }
        }

        private void DashboardListView_ItemActivate(object sender, EventArgs e)
        {
            if (dashboardListView.SelectedItems.Count == 0) return;
            var selected = dashboardListView.SelectedItems[0];

            // Use Tag (drive root like "C:\") if available. Previously code used the visible text which contained extra info -> Directory.Exists failed.
            var path = selected.Tag as string ?? selected.Text;

            if (Directory.Exists(path))
            {
                var folderList = new FolderListForm(path);
                folderList.Show(this);
            }
        }

        private void InitializeWatchers()
        {
            // Office file extensions to monitor - PPT, Excel, Word, PDF only
            string[] officeExtensions = { "*.pdf", "*.doc", "*.docx", "*.xls", "*.xlsx", "*.ppt", "*.pptx" };

            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
            {
                AddDriveToDashboard(drive);

                // Create separate watchers for each file type
                foreach (var extension in officeExtensions)
                {
                    var watcher = new FileSystemWatcher(drive.Name)
                    {
                        IncludeSubdirectories = true,
                        EnableRaisingEvents = false, // Don't enable yet
                        NotifyFilter = NotifyFilters.FileName,
                        Filter = extension
                    };
                    watcher.Created += FileCreated;
                    watchers.Add(watcher);
                }
            }
        }

        private void EnableFileWatchers()
        {
            foreach (var watcher in watchers)
            {
                watcher.EnableRaisingEvents = true;
            }
        }

        private void AddDriveToDashboard(DriveInfo drive)
        {
            int folderCount = 0, fileCount = 0;
            string status = "Ready";
            string totalSize = "N/A";
            string freeSpace = "N/A";

            try
            {
                // Get drive size information
                totalSize = FormatBytes(drive.TotalSize);
                freeSpace = FormatBytes(drive.AvailableFreeSpace);

                // Count folders and office files (with timeout for large drives)
                var task = Task.Run(() => {
                    folderCount = Directory.GetDirectories(drive.Name, "*", SearchOption.TopDirectoryOnly).Length;
                    fileCount = GetOfficeFileCount(drive.Name);
                });

                if (task.Wait(2000)) // 2 second timeout
                {
                    // Task completed within timeout
                }
                else
                {
                    status = "Counting...";
                }
            }
            catch (UnauthorizedAccessException)
            {
                status = "Access Denied";
            }
            catch (Exception)
            {
                status = "Error";
            }

            var driveLabel = $"{drive.Name} [{drive.DriveType}]";
            if (!string.IsNullOrEmpty(drive.VolumeLabel))
                driveLabel = $"{drive.Name} ({drive.VolumeLabel}) [{drive.DriveType}]";

            // Keep a clean Tag (drive root like "C:\") for actions; visible Text contains richer label.
            var item = new ListViewItem(new[] {
                driveLabel,
                totalSize,
                freeSpace,
                folderCount.ToString(),
                fileCount.ToString(),
                status
            })
            {
                Tag = drive.Name // important: use this when opening the drive on activation
            };

            // Set icon based on drive type
            switch (drive.DriveType)
            {
                case DriveType.Fixed:
                    item.ImageKey = "HDD";
                    break;
                case DriveType.Removable:
                    item.ImageKey = "USB";
                    break;
                case DriveType.Network:
                    item.ImageKey = "Network";
                    break;
                case DriveType.CDRom:
                    item.ImageKey = "CD";
                    break;
                default:
                    item.ImageKey = "HDD";
                    break;
            }

            // Color code by drive type
            switch (drive.DriveType)
            {
                case DriveType.Fixed:
                    item.BackColor = Color.LightBlue;
                    break;
                case DriveType.Removable:
                    item.BackColor = Color.LightGreen;
                    break;
                case DriveType.Network:
                    item.BackColor = Color.LightYellow;
                    break;
                default:
                    item.BackColor = Color.LightGray;
                    break;
            }

            dashboardListView.Items.Add(item);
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

        private int GetOfficeFileCount(string path)
        {
            string[] officeExtensions = { "*.pdf", "*.doc", "*.docx", "*.xls", "*.xlsx", "*.ppt", "*.pptx" };
            int count = 0;

            try
            {
                foreach (var extension in officeExtensions)
                {
                    count += Directory.GetFiles(path, extension, SearchOption.TopDirectoryOnly).Length;
                }
            }
            catch
            {
                // Handle access denied or other errors
            }

            return count;
        }

        private string GetFileTypeDescription(string extension)
        {
            return extension switch
            {
                ".pdf" => "PDF Document",
                ".doc" or ".docx" => "Word Document",
                ".xls" or ".xlsx" => "Excel Spreadsheet",
                ".ppt" or ".pptx" => "PowerPoint Presentation",
                _ => "Office File"
            };
        }

        private void FileCreated(object sender, FileSystemEventArgs e)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<object, FileSystemEventArgs>(FileCreated), sender, e);
                return;
            }

            // Only show notifications for new files after initialization is complete
            if (!isInitializing)
            {
                string fileType = GetFileTypeDescription(Path.GetExtension(e.Name).ToLower());
                trayIcon.ShowBalloonTip(5000, "Office File Added", $"New {fileType}: {Path.GetFileName(e.Name)} - Click to view", ToolTipIcon.Info);
            }

            UpdateDashboard();
            // Also update chart after new file event
            UpdateSummaryChart();
        }

        private void UpdateDashboard()
        {
            if (InvokeRequired)
            {
                Invoke(new Action(UpdateDashboard));
                return;
            }

            dashboardListView.Items.Clear();
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
            {
                AddDriveToDashboard(drive);
            }

            // Refresh chart data whenever dashboard is refreshed
            UpdateSummaryChart();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Minimize to tray instead of closing when the user explicitly closes the window.
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                trayIcon.ShowBalloonTip(3000, "FileManager", "Application minimized to tray. Click tray icon to restore.", ToolTipIcon.Info);
            }
            else
            {
                try
                {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                }
                catch { }
                base.OnFormClosing(e);
            }
        }
    }
}