using P2PFileSharing.Models;
using P2PFileSharing.Network;
using P2PFileSharing.Services;
using System.Net.NetworkInformation;

namespace P2PFileSharing
{
    public partial class Form1 : Form
    {
        private readonly FileSearchService _fileSearchService = new();
        private ComboBox cboAdapters = null!;
        private TextBox txtPeerName = null!;
        private TextBox txtShareFolder = null!;
        private TextBox txtKeyword = null!;
        private Button btnToggle = null!;
        private Button btnChooseFolder = null!;
        private Button btnScan = null!;
        private Button btnSearch = null!;
        private ListView lvLocalFiles = null!;
        private ListView lvSearchResults = null!;
        private ListView lvPeers = null!;
        private ListBox lstLogs = null!;
        private Label lblLocalFiles = null!;
        private Label lblSearchResults = null!;

        private UdpDiscoveryService? _discoveryService;
        private CancellationTokenSource? _scanCts;
        private Task? _scanTask;
        private CancellationTokenSource? _searchCts;
        private Task? _searchTask;
        private bool _isRunning;
        private bool _isClosing;
        private bool _isDisposed;

        public Form1()
        {
            InitializeComponent();
            BuildUi();
            LoadNetworkAdapters();

            _fileSearchService.LocalFilesUpdated += UpdateLocalFiles;
            _fileSearchService.SearchResultsUpdated += UpdateSearchResults;
            _fileSearchService.Log += AddLog;
            Load += Form1_Load;
            FormClosing += Form1_FormClosing;
        }

        private void BuildUi()
        {
            Text = "P2P File Sharing";
            ClientSize = new Size(1080, 720);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;

            var header = new Panel { Dock = DockStyle.Fill };
            header.Controls.Add(new Label { Text = "Card mạng:", Left = 12, Top = 18, Width = 75 });
            cboAdapters = new ComboBox
            {
                Left = 90,
                Top = 13,
                Width = 360,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            header.Controls.Add(cboAdapters);

            header.Controls.Add(new Label { Text = "Tên máy:", Left = 465, Top = 18, Width = 65 });
            txtPeerName = new TextBox
            {
                Left = 530,
                Top = 13,
                Width = 200,
                MaxLength = 64,
                Text = Environment.MachineName
            };
            header.Controls.Add(txtPeerName);

            btnToggle = new Button
            {
                Text = "Bắt đầu",
                Left = 745,
                Top = 11,
                Width = 110,
                Height = 30
            };
            btnToggle.Click += BtnToggle_Click;
            header.Controls.Add(btnToggle);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            tabs.TabPages.Add(BuildSearchTab());
            tabs.TabPages.Add(BuildNetworkTab());

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(8)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(tabs, 0, 1);
            Controls.Add(layout);
        }

        private TabPage BuildSearchTab()
        {
            var tab = new TabPage("Chia sẻ & tìm kiếm") { Padding = new Padding(8) };

            var folderPanel = new Panel { Dock = DockStyle.Fill };
            folderPanel.Controls.Add(new Label { Text = "Thư mục chia sẻ:", Left = 4, Top = 10, Width = 112 });
            txtShareFolder = new TextBox
            {
                Left = 120,
                Top = 6,
                Width = 680,
                ReadOnly = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
            };
            folderPanel.Controls.Add(txtShareFolder);

            btnChooseFolder = new Button
            {
                Text = "Chọn thư mục",
                Left = 810,
                Top = 4,
                Width = 110,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnChooseFolder.Click += async (_, _) => await ChooseFolderAsync();
            folderPanel.Controls.Add(btnChooseFolder);

            btnScan = new Button
            {
                Text = "Quét & băm",
                Left = 928,
                Top = 4,
                Width = 105,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnScan.Click += async (_, _) => await ScanSafeAsync();
            folderPanel.Controls.Add(btnScan);

            var searchPanel = new Panel { Dock = DockStyle.Fill };
            searchPanel.Controls.Add(new Label { Text = "Từ khóa:", Left = 4, Top = 10, Width = 112 });
            txtKeyword = new TextBox
            {
                Left = 120,
                Top = 6,
                Width = 680,
                MaxLength = AppConfig.MaxSearchKeywordLength,
                Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right
            };
            txtKeyword.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await StartSearchAsync();
                }
            };
            searchPanel.Controls.Add(txtKeyword);

            btnSearch = new Button
            {
                Text = "Tìm trong Peer",
                Left = 810,
                Top = 4,
                Width = 223,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnSearch.Click += async (_, _) => await StartSearchAsync();
            searchPanel.Controls.Add(btnSearch);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                Size = new Size(1000, 560),
                SplitterDistance = 510,
                Panel1MinSize = 300,
                Panel2MinSize = 300
            };

            lblLocalFiles = new Label { Dock = DockStyle.Top, Height = 25, Text = "File đang chia sẻ" };
            lvLocalFiles = CreateFileListView();
            split.Panel1.Controls.Add(lvLocalFiles);
            split.Panel1.Controls.Add(lblLocalFiles);

            lblSearchResults = new Label { Dock = DockStyle.Top, Height = 25, Text = "Kết quả tìm kiếm" };
            lvSearchResults = CreateFileListView();
            lvSearchResults.Columns.Add("Nguồn", 90);
            split.Panel2.Controls.Add(lvSearchResults);
            split.Panel2.Controls.Add(lblSearchResults);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(4)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(folderPanel, 0, 0);
            layout.Controls.Add(searchPanel, 0, 1);
            layout.Controls.Add(split, 0, 2);
            tab.Controls.Add(layout);
            return tab;
        }

        private TabPage BuildNetworkTab()
        {
            var tab = new TabPage("Peer & nhật ký") { Padding = new Padding(8) };
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                Size = new Size(1000, 560),
                SplitterDistance = 430,
                Panel1MinSize = 250,
                Panel2MinSize = 300
            };

            var peersGroup = new GroupBox { Dock = DockStyle.Fill, Text = "Peer đang Online" };
            lvPeers = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true
            };
            lvPeers.Columns.Add("Tên Peer", 170);
            lvPeers.Columns.Add("Địa chỉ IP", 140);
            lvPeers.Columns.Add("TCP", 70);
            peersGroup.Controls.Add(lvPeers);

            var logsGroup = new GroupBox { Dock = DockStyle.Fill, Text = "Nhật ký hệ thống" };
            lstLogs = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };
            logsGroup.Controls.Add(lstLogs);

            split.Panel1.Controls.Add(peersGroup);
            split.Panel2.Controls.Add(logsGroup);
            tab.Controls.Add(split);
            return tab;
        }

        private static ListView CreateFileListView()
        {
            var list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            list.Columns.Add("Tên file", 220);
            list.Columns.Add("Kích thước", 95);
            list.Columns.Add("SHA-256", 155);
            return list;
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
            string defaultFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "ShareP2P");
            try
            {
                Directory.CreateDirectory(defaultFolder);
                txtShareFolder.Text = defaultFolder;
                _scanTask = ScanSafeAsync();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AddLog($"Không thể tạo thư mục chia sẻ mặc định: {ex.Message}");
            }
        }

        private void LoadNetworkAdapters()
        {
            cboAdapters.Items.Clear();
            try
            {
                foreach (NetworkAdapterOption adapter in NetworkHelper.GetAvailableAdapters())
                    cboAdapters.Items.Add(adapter);
            }
            catch (NetworkInformationException ex)
            {
                AddLog($"Không thể liệt kê card mạng: {ex.Message}");
            }

            if (cboAdapters.Items.Count > 0)
                cboAdapters.SelectedIndex = 0;
            else
                AddLog("[Cảnh báo] Không tìm thấy card mạng IPv4 nào đang kết nối.");
        }

        private async void BtnToggle_Click(object? sender, EventArgs e)
        {
            if (_isRunning)
            {
                await StopDiscoveryAsync();
                return;
            }

            if (cboAdapters.SelectedItem is not NetworkAdapterOption selectedAdapter)
            {
                MessageBox.Show(this, "Vui lòng chọn một card mạng trước khi bắt đầu.");
                return;
            }

            string peerName = string.IsNullOrWhiteSpace(txtPeerName.Text)
                ? Environment.MachineName
                : txtPeerName.Text.Trim();
            var discovery = new UdpDiscoveryService(peerName, AppConfig.DefaultTcpPort, selectedAdapter);
            discovery.OnPeerListChanged += UpdatePeerList;
            discovery.OnLog += AddLog;

            try
            {
                discovery.Start();
                _discoveryService = discovery;
                _fileSearchService.AttachDiscovery(discovery);
                _isRunning = true;
                btnToggle.Text = "Dừng";
                cboAdapters.Enabled = false;
                txtPeerName.Enabled = false;
            }
            catch (Exception ex)
            {
                discovery.Dispose();
                MessageBox.Show(this, $"Không thể khởi động Discovery: {ex.Message}");
            }
        }

        private async Task StopDiscoveryAsync()
        {
            UdpDiscoveryService? discovery = _discoveryService;
            if (discovery == null)
                return;

            _fileSearchService.DetachDiscovery(discovery);
            _discoveryService = null;
            try
            {
                await discovery.StopAsync();
            }
            catch (Exception ex)
            {
                AddLog($"Lỗi khi dừng Discovery: {ex.Message}");
            }
            finally
            {
                discovery.OnPeerListChanged -= UpdatePeerList;
                discovery.OnLog -= AddLog;
                discovery.Dispose();
                _isRunning = false;
                btnToggle.Text = "Bắt đầu";
                cboAdapters.Enabled = true;
                txtPeerName.Enabled = true;
                UpdatePeerList(new List<PeerInfo>());
            }
        }

        private async Task ChooseFolderAsync()
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Chọn thư mục chứa các file cho phép chia sẻ",
                SelectedPath = txtShareFolder.Text
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            txtShareFolder.Text = dialog.SelectedPath;
            _scanTask = ScanSafeAsync();
            await _scanTask;
        }

        private async Task ScanSafeAsync()
        {
            string folder = txtShareFolder.Text;
            if (string.IsNullOrWhiteSpace(folder))
                return;

            btnChooseFolder.Enabled = false;
            btnScan.Enabled = false;
            _scanCts?.Dispose();
            _scanCts = new CancellationTokenSource();
            try
            {
                await _fileSearchService.ScanFolderAsync(folder, _scanCts.Token);
            }
            catch (OperationCanceledException)
            {
                AddLog("[Chia sẻ] Đã hủy quét thư mục.");
            }
            catch (Exception ex)
            {
                AddLog($"[Chia sẻ] Lỗi quét thư mục: {ex.Message}");
                MessageBox.Show(this, $"Không thể quét thư mục chia sẻ: {ex.Message}");
            }
            finally
            {
                _scanCts.Dispose();
                _scanCts = null;
                if (!IsDisposed)
                {
                    btnChooseFolder.Enabled = true;
                    btnScan.Enabled = true;
                }
            }
        }

        private async Task StartSearchAsync()
        {
            if (_searchTask is { IsCompleted: false })
                return;

            _searchTask = SearchAsync();
            try
            {
                await _searchTask;
            }
            finally
            {
                _searchTask = null;
            }
        }

        private async Task SearchAsync()
        {
            string keyword = txtKeyword.Text.Trim();
            if (keyword.Length == 0)
            {
                MessageBox.Show(this, "Hãy nhập từ khóa tìm kiếm.", "Thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_discoveryService == null)
            {
                MessageBox.Show(this, "Hãy bấm Bắt đầu để kết nối và khám phá Peer trước.");
                return;
            }

            btnSearch.Enabled = false;
            _searchCts?.Dispose();
            _searchCts = new CancellationTokenSource();
            try
            {
                await _fileSearchService.SearchAsync(keyword, _searchCts.Token);
            }
            catch (OperationCanceledException)
            {
                AddLog("[Tìm kiếm] Đã hủy phiên tìm kiếm.");
            }
            catch (Exception ex)
            {
                AddLog($"[Tìm kiếm] Lỗi: {ex.Message}");
                MessageBox.Show(this, $"Không thể tìm kiếm: {ex.Message}");
            }
            finally
            {
                _searchCts.Dispose();
                _searchCts = null;
                if (!IsDisposed)
                    btnSearch.Enabled = true;
            }
        }

        private void UpdateLocalFiles(List<SharedFileInfo> files)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(() => UpdateLocalFiles(files));
                return;
            }

            lvLocalFiles.BeginUpdate();
            lvLocalFiles.Items.Clear();
            foreach (SharedFileInfo file in files)
            {
                var item = new ListViewItem(file.FileName);
                item.SubItems.Add(FormatSize(file.FileSize));
                item.SubItems.Add(ShortHash(file.FileHash));
                lvLocalFiles.Items.Add(item);
            }
            lvLocalFiles.EndUpdate();
            lblLocalFiles.Text = $"File đang chia sẻ ({files.Count})";
        }

        private void UpdateSearchResults(List<SharedFileInfo> results)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(() => UpdateSearchResults(results));
                return;
            }

            lvSearchResults.BeginUpdate();
            lvSearchResults.Items.Clear();
            foreach (SharedFileInfo file in results)
            {
                var item = new ListViewItem(file.FileName);
                item.SubItems.Add(FormatSize(file.FileSize));
                item.SubItems.Add(ShortHash(file.FileHash));
                item.SubItems.Add(file.HolderIps.Count.ToString());
                lvSearchResults.Items.Add(item);
            }
            lvSearchResults.EndUpdate();
            lblSearchResults.Text = $"Kết quả tìm kiếm ({results.Count})";
        }

        private void UpdatePeerList(List<PeerInfo> peers)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(() => UpdatePeerList(peers));
                return;
            }

            lvPeers.BeginUpdate();
            lvPeers.Items.Clear();
            foreach (PeerInfo peer in peers)
            {
                var item = new ListViewItem(peer.PeerName);
                item.SubItems.Add(peer.IpAddress);
                item.SubItems.Add(peer.TcpPort.ToString());
                lvPeers.Items.Add(item);
            }
            lvPeers.EndUpdate();
        }

        private void AddLog(string message)
        {
            if (IsDisposed || !IsHandleCreated)
                return;
            if (InvokeRequired)
            {
                BeginInvoke(() => AddLog(message));
                return;
            }

            lstLogs.Items.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
            if (lstLogs.Items.Count > 1000)
                lstLogs.Items.RemoveAt(0);
            lstLogs.TopIndex = lstLogs.Items.Count - 1;
        }

        private async void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (!_isClosing && (_discoveryService != null || _scanTask is { IsCompleted: false }))
            {
                e.Cancel = true;
                _isClosing = true;
                _scanCts?.Cancel();
                _searchCts?.Cancel();
                await StopDiscoveryAsync();
                if (_scanTask != null)
                    await _scanTask;
                if (_searchTask != null)
                    await _searchTask;
                Close();
                return;
            }

            if (!_isDisposed)
            {
                _fileSearchService.Dispose();
                _isDisposed = true;
            }
        }

        private static string FormatSize(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unitIndex = 0;
            while (value >= 1024 && unitIndex < units.Length - 1)
            {
                value /= 1024;
                unitIndex++;
            }

            return $"{value:0.#} {units[unitIndex]}";
        }

        private static string ShortHash(string hash) =>
            hash.Length > 16 ? $"{hash[..16]}..." : hash;
    }
}
