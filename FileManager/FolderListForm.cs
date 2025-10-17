using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FileManager
{
    public class FolderListForm : Form
    {
        private ListView folderListView;
        private string rootPath;

        public FolderListForm(string rootPath)
        {
            this.rootPath = rootPath;
            Text = $"Folders - {rootPath}";
            Width = 700;
            Height = 500;
            InitializeComponents();
            LoadFolders();
        }

        private void InitializeComponents()
        {
            // Create main panel
            var mainPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(5)
            };

            // Add title
            var titleLabel = new Label
            {
                Text = $"📁 Office Files Explorer - {rootPath}",
                Font = new System.Drawing.Font("Segoe UI", 12, System.Drawing.FontStyle.Bold),
                ForeColor = System.Drawing.Color.DarkBlue,
                Dock = DockStyle.Top,
                Height = 40,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = System.Drawing.Color.LightBlue
            };

            // Create image list for folders
            var imageList = new ImageList
            {
                ImageSize = new Size(32, 32),
                ColorDepth = ColorDepth.Depth32Bit
            };
            imageList.Images.Add("folder", SystemIcons.Shield.ToBitmap());

            folderListView = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Tile,
                FullRowSelect = true,
                GridLines = true,
                Font = new System.Drawing.Font("Segoe UI", 10),
                BackColor = System.Drawing.Color.White,
                TileSize = new Size(320, 60),
                LargeImageList = imageList,
                SmallImageList = imageList
            };
            
            folderListView.Columns.Add("📂 Folder Path", 400);
            folderListView.Columns.Add("📁 Subfolders", 100);
            folderListView.Columns.Add("📄 Office Files", 120);
            folderListView.ItemActivate += FolderListView_ItemActivate;
            
            mainPanel.Controls.Add(folderListView);
            mainPanel.Controls.Add(titleLabel);
            Controls.Add(mainPanel);
        }

        private void LoadFolders()
        {
            folderListView.Items.Clear();
            string[] directories;
            try
            {
                directories = Directory.GetDirectories(rootPath);
            }
            catch
            {
                return;
            }

            foreach (var dir in directories.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                int folderCount = 0, fileCount = 0;
                try
                {
                    folderCount = Directory.GetDirectories(dir, "*", SearchOption.AllDirectories).Length;
                    fileCount = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length;
                }
                catch { /* skip access denied */ }

                var item = new ListViewItem(new[] { dir, folderCount.ToString(), fileCount.ToString() });
                item.ImageKey = "folder";
                folderListView.Items.Add(item);
            }
        }

        private void FolderListView_ItemActivate(object sender, EventArgs e)
        {
            if (folderListView.SelectedItems.Count == 0) return;
            var selected = folderListView.SelectedItems[0];
            var path = selected.Text;
            if (Directory.Exists(path))
            {
                var details = new FolderDetailsForm(path);
                details.Show(this);
            }
        }
    }
}