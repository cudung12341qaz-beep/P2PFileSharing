using P2PFileSharing.Models;
using P2PFileSharing.Services;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace P2PFileSharing;

public partial class MainForm : Form
{
    private readonly IDiscoveryService _discovery;
    private readonly IFileSearchService _search;
    private readonly ITransferService _transfer;

    private CancellationTokenSource? _cts;
    private string _shareFolder = "";

    public MainForm(IDiscoveryService discovery, IFileSearchService search, ITransferService transfer)
    {
        _discovery = discovery;
        _search = search;
        _transfer = transfer;

        InitializeComponent();
        Theme.Apply(this);
        txtPeerName.Text = Environment.MachineName;

        // --- Gắn sự kiện giao diện ---
        Load += MainForm_Load;
        FormClosing += MainForm_FormClosing;
        txtPeerName.Validated += (_, _) => _discovery.PeerName = txtPeerName.Text.Trim();
        btnChooseFolder.Click += async (_, _) => await ChooseFolderAsync();
        btnSearch.Click += async (_, _) => await SearchAsync();
        txtKeyword.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SearchAsync(); }
        };
        btnDownload.Click += async (_, _) => await DownloadSelectedAsync();
        btnCancel.Click += (_, _) => _cts?.Cancel();
        btnOpenFolder.Click += (_, _) => OpenShareFolder();
        lvResults.DoubleClick += async (_, _) => await DownloadSelectedAsync();
    }

    // ============ KHỞI ĐỘNG / ĐÓNG ============
    private void MainForm_Load(object? sender, EventArgs e)
    {
        // Đăng ký nhận sự kiện từ các dịch vụ (có thể bắn từ luồng nền)
        _discovery.PeerListUpdated += OnPeerListUpdated;
        _search.LocalFilesUpdated += OnLocalFilesUpdated;
        _search.SearchResultsUpdated += OnSearchResultsUpdated;
        _discovery.Log += AppendLog;
        _search.Log += AppendLog;
        _transfer.Log += AppendLog;

        _discovery.PeerName = txtPeerName.Text.Trim();
        lblNetInfo.Text = $"IP LAN: {_discovery.LocalIp}   Cổng UDP: 8888   TCP: 9999";

        // Thư mục chia sẻ mặc định: Documents\ShareP2P
        _shareFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ShareP2P");
        Directory.CreateDirectory(_shareFolder);
        lblFolder.Text = _shareFolder;

        _transfer.StartServer();
        _discovery.Start();
        lblStatusState.Text = "Đang chạy";
        AppendLog($"Node '{txtPeerName.Text}' đã khởi động, IP {_discovery.LocalIp}.");
        _ = ScanSafeAsync();
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _cts?.Cancel();
        try
        {
            _discovery.Stop();     // TV1: phát BYE trước khi đóng socket
            _transfer.StopServer();
        }
        catch { /* đang thoát, bỏ qua lỗi dọn dẹp */ }
    }

    // ============ CẬP NHẬT UI AN TOÀN ĐA LUỒNG ============
    // Mọi event từ dịch vụ có thể đến từ luồng nền. Control chỉ được chạm
    // vào trên UI thread -> luôn đi qua hàm này (BeginInvoke = không chặn luồng gọi).
    private void UI(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) BeginInvoke(action);
        else action();
    }

    private void AppendLog(string message) => UI(() =>
        txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}"));

    private void OnPeerListUpdated(List<PeerInfo> peers) => UI(() =>
    {
        lvPeers.BeginUpdate();
        lvPeers.Items.Clear();
        foreach (var p in peers)
        {
            var item = new ListViewItem(p.PeerName);
            item.SubItems.Add(p.IpAddress);
            item.SubItems.Add(p.TcpPort.ToString());
            lvPeers.Items.Add(item);
        }
        lvPeers.EndUpdate();
        grpPeers.Text = $"2. CÁC MÁY TRẠM ĐANG ONLINE (LAN PEERS) - {peers.Count} máy";
        lblStatusPeers.Text = $"Máy online: {peers.Count}";
    });

    private void OnLocalFilesUpdated(List<SharedFileInfo> files) => UI(() =>
    {
        lvShared.BeginUpdate();
        lvShared.Items.Clear();
        foreach (var f in files)
        {
            var item = new ListViewItem(f.FileName);
            item.SubItems.Add(FormatSize(f.FileSize));
            item.SubItems.Add(ShortHash(f.FileHash));
            lvShared.Items.Add(item);
        }
        lvShared.EndUpdate();
        lblStatusFiles.Text = $"File chia sẻ: {files.Count}";
        AppendLog($"Đang chia sẻ {files.Count} file.");
    });

    private void OnSearchResultsUpdated(List<SharedFileInfo> results) => UI(() =>
    {
        lvResults.BeginUpdate();
        lvResults.Items.Clear();
        foreach (var f in results)
        {
            var item = new ListViewItem(f.FileName) { Tag = f };
            item.SubItems.Add(FormatSize(f.FileSize));
            item.SubItems.Add($"{f.HolderIps.Count} Peers");
            lvResults.Items.Add(item);
        }
        lvResults.EndUpdate();
        AppendLog($"Tìm thấy {results.Count} file khớp từ khóa.");
    });

    // ============ XỬ LÝ NÚT BẤM ============
    private async Task ChooseFolderAsync()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Chọn thư mục để chia sẻ",
            SelectedPath = _shareFolder
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _shareFolder = dlg.SelectedPath;
        lblFolder.Text = _shareFolder;
        await ScanSafeAsync();
    }

    private async Task ScanSafeAsync()
    {
        btnChooseFolder.Enabled = false;
        try { await _search.ScanFolderAsync(_shareFolder); }   // TV3: băm SHA-256 chạy nền
        catch (Exception ex) { AppendLog($"Lỗi quét thư mục: {ex.Message}"); }
        finally { btnChooseFolder.Enabled = true; }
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
        if (lvPeers.Items.Count == 0)
            AppendLog("Cảnh báo: chưa có máy nào online, kết quả có thể rỗng.");

        btnSearch.Enabled = false;
        lvResults.Items.Clear();
        AppendLog($"Gửi SEARCH_REQ với từ khóa \"{keyword}\"...");
        try { await _search.SearchAsync(keyword); }
        catch (Exception ex) { AppendLog($"Lỗi tìm kiếm: {ex.Message}"); }
        finally { btnSearch.Enabled = true; }
    }

    private async Task DownloadSelectedAsync()
    {
        if (_cts != null) return;   // đang tải rồi
        if (lvResults.SelectedItems.Count == 0 || lvResults.SelectedItems[0].Tag is not SharedFileInfo file)
        {
            MessageBox.Show(this, "Hãy chọn 1 file trong bảng kết quả tìm kiếm.", "Thông báo",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        btnDownload.Enabled = false;
        btnCancel.Enabled = true;
        lblCurrentFile.Text = $"Đang tải: {file.FileName}";
        progressBar.Value = 0;
        _cts = new CancellationTokenSource();

        // Progress<T> tạo trên UI thread => callback tự chạy lại trên UI thread.
        var progress = new Progress<(int Done, int Total)>(p =>
        {
            int percent = p.Total == 0 ? 0 : p.Done * 100 / p.Total;
            progressBar.Value = Math.Clamp(percent, 0, 100);
            lblProgress.Text = $"{percent}% ({p.Done}/{p.Total} mảnh)";
        });

        try
        {
            AppendLog($"Bắt đầu tải {file.FileName} từ {file.HolderIps.Count} nguồn.");
            bool ok = await _transfer.DownloadFileAsync(file, _shareFolder, progress, _cts.Token);
            AppendLog(ok ? $"TẢI THÀNH CÔNG: {file.FileName}" : $"TẢI THẤT BẠI: {file.FileName}");
            MessageBox.Show(this,
                ok ? "Tải xong và mã SHA-256 khớp!" : "Tải thất bại hoặc sai mã băm.",
                "Kết quả", MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }
        catch (OperationCanceledException) { AppendLog("Đã hủy tải file."); }
        catch (Exception ex) { AppendLog($"Lỗi tải file: {ex.Message}"); }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            btnDownload.Enabled = true;
            btnCancel.Enabled = false;
            lblCurrentFile.Text = "Đang tải: (không có)";
        }
    }

    private void OpenShareFolder()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            { FileName = _shareFolder, UseShellExecute = true });
        }
        catch (Exception ex) { AppendLog($"Không mở được thư mục: {ex.Message}"); }
    }

    // ============ HÀM TIỆN ÍCH ============
    private static string FormatSize(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB" };
        double v = bytes;
        int i = 0;
        while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
        return $"{v:0.#} {units[i]}";
    }

    private static string ShortHash(string h) => h.Length > 12 ? h[..12] + "..." : h;
}