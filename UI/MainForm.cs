using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using P2PFileSharing.Models;
using P2PFileSharing.Network;
using P2PFileSharing.Services;

namespace P2PFileSharing;

// Giao diện chính: 4 khu vực (thư mục chia sẻ, máy online, tìm kiếm và tải, tiến trình và nhật ký)
internal class MainForm : Form
{
    private readonly UdpDiscoveryAdapter _discovery;
    private readonly FileSearchAdapter _search;
    private readonly TcpTransferAdapter _transfer;

    private List<SharedFileInfo> _results = new();
    private string? _folder;

    private readonly DataGridView _gridLocal = NewGrid("Tên file", "Kích cỡ", "SHA-256");
    private readonly DataGridView _gridPeers = NewGrid("Tên máy", "Địa chỉ IP", "Cổng TCP");
    private readonly DataGridView _gridResults = NewGrid("Tên file", "Kích cỡ", "Nguồn");

    private readonly TextBox _txtName = new();
    private readonly Label _lblIp = new();
    private readonly TextBox _txtKeyword = new();
    private readonly PillLabel _pillPath = new();
    private readonly RoundButton _btnOpen = new() { Text = "Mở thư mục" };
    private readonly RoundButton _btnChoose = new() { Text = "Chọn thư mục" };
    private readonly RoundButton _btnSearch = new() { Text = "Tìm kiếm" };
    private readonly RoundButton _btnDownload = new() { Text = "TẢI FILE VỀ" };
    private readonly RoundButton _btnCancel = new() { Text = "Hủy tải", Fill = UiColors.Danger, HoverFill = UiColors.DangerHover, ForeColor = Color.White };
    private readonly Label _lblFile = new() { Text = "Chưa tải file nào" };
    private readonly Label _lblPercent = new() { Text = "0%" };
    private readonly FlatProgress _progress = new();
    private readonly RichTextBox _log = new();

    public MainForm(UdpDiscoveryAdapter discovery, FileSearchAdapter search, TcpTransferAdapter transfer)
    {
        _discovery = discovery;
        _search = search;
        _transfer = transfer;

        Text = "P2P File Sharing";
        Font = new Font("Segoe UI", 9.5f);
        BackColor = UiColors.Page;
        ClientSize = new Size(1200, 760);
        MinimumSize = new Size(1000, 640);
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;

        BuildUi();
        Wire();
    }

    // ---------- Dựng giao diện ----------

    private void BuildUi()
    {
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(12),
            BackColor = UiColors.Page
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        body.Controls.Add(BuildLocalCard(), 0, 0);
        body.Controls.Add(BuildPeersCard(), 1, 0);
        body.Controls.Add(BuildSearchCard(), 0, 1);
        body.Controls.Add(BuildProgressCard(), 1, 1);

        Controls.Add(body);            // vùng giữa
        Controls.Add(BuildHeader());   // thanh trên cùng
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UiColors.Header };

        var title = new Label
        {
            Text = "P2P File Sharing",
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            BackColor = UiColors.Header,
            Font = new Font("Segoe UI Semibold", 13f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(68, 0, 0, 0)
        };

        var logo = new Panel { Location = new Point(24, 16), Size = new Size(32, 32), BackColor = UiColors.Header };
        logo.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var path = Gfx.Round(new Rectangle(0, 0, 31, 31), 8);
            using var accent = new SolidBrush(UiColors.Accent);
            g.FillPath(accent, path);
            using var white = new SolidBrush(Color.White);
            g.FillEllipse(white, 6, 12, 8, 8);
            g.FillEllipse(white, 18, 12, 8, 8);
            using var pen = new Pen(Color.White, 2);
            g.DrawLine(pen, 14, 16, 18, 16);
        };

        _txtName.BorderStyle = BorderStyle.None;
        _txtName.BackColor = UiColors.Header;
        _txtName.ForeColor = Color.White;
        _txtName.Font = new Font("Segoe UI Semibold", 10f);
        _txtName.Width = 140;

        StyleHeaderValue(_lblIp);
        _lblIp.Text = _discovery.LocalIp;
        var ports = new Label { Text = $"{AppConfig.UdpDiscoveryPort} / {AppConfig.DefaultTcpPort}" };
        StyleHeaderValue(ports);

        var chips = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = UiColors.Header,
            Margin = Padding.Empty
        };
        chips.Controls.Add(Chip("Tên máy", _txtName, 190));
        chips.Controls.Add(Chip("IP LAN", _lblIp, 150));
        chips.Controls.Add(Chip("Cổng UDP / TCP", ports, 150));
        chips.Controls.Add(StatusChip());

        header.Controls.Add(title);
        header.Controls.Add(chips);
        header.Controls.Add(logo);
        logo.BringToFront();
        return header;
    }

    private static void StyleHeaderValue(Label l)
    {
        l.AutoSize = true;
        l.ForeColor = Color.White;
        l.BackColor = UiColors.Header;
        l.Font = new Font("Segoe UI Semibold", 10f);
    }

    private static Panel Chip(string caption, Control value, int width)
    {
        var p = new Panel { Width = width, Height = 64, BackColor = UiColors.Header, Margin = Padding.Empty };
        var cap = new Label
        {
            Text = caption,
            AutoSize = true,
            ForeColor = Color.FromArgb(154, 163, 189),
            BackColor = UiColors.Header,
            Font = new Font("Segoe UI", 8f),
            Location = new Point(16, 12)
        };
        value.Location = new Point(16, 30);
        p.Controls.Add(cap);
        p.Controls.Add(value);
        return p;
    }

    private static Panel StatusChip()
    {
        var p = new Panel { Width = 140, Height = 64, BackColor = UiColors.Header, Margin = Padding.Empty };
        p.Controls.Add(new Label
        {
            Text = "●",
            AutoSize = true,
            ForeColor = Color.FromArgb(52, 211, 153),
            BackColor = UiColors.Header,
            Location = new Point(16, 21)
        });
        var text = new Label { Text = "Đang chạy", Location = new Point(34, 22) };
        StyleHeaderValue(text);
        p.Controls.Add(text);
        return p;
    }

    // Thẻ 1: thư mục chia sẻ của tôi
    private Control BuildLocalCard()
    {
        var card = NewCard();
        card.Controls.Add(_gridLocal);
        var folderBar = Bar(DockStyle.Bottom, 46, (_btnOpen, 120), (_btnChoose, 150), (_pillPath, 0));
        folderBar.Padding = new Padding(0, 8, 0, 0);   // hàng nút sát đáy thẻ hơn
        card.Controls.Add(folderBar);
        card.Controls.Add(CardTitle("Thư mục chia sẻ của tôi"));
        return card;
    }

    // Thẻ 2: các máy đang online
    private Control BuildPeersCard()
    {
        var card = NewCard();
        card.Controls.Add(_gridPeers);
        card.Controls.Add(CardTitle("Các máy đang online"));
        return card;
    }

    // Thẻ 3: tìm kiếm và tải file
    private Control BuildSearchCard()
    {
        var card = NewCard();

        _txtKeyword.Font = new Font("Segoe UI", 10f);
        _txtKeyword.PlaceholderText = "Nhập từ khóa tên file...";
        var host = new RoundBox(_txtKeyword);

        card.Controls.Add(_gridResults);
        card.Controls.Add(CenterBar(_btnDownload, 140, 34));
        var searchBar = Bar(DockStyle.Top, 46, (host, 0), (_btnSearch, 100));
        searchBar.Padding = new Padding(0, 6, 0, 6);
        card.Controls.Add(searchBar);
        card.Controls.Add(CardTitle("Tìm kiếm và tải file trên mạng"));
        return card;
    }

    // Thẻ 4: tiến trình tải và nhật ký
    private Control BuildProgressCard()
    {
        var card = NewCard();

        _log.Dock = DockStyle.Fill;
        _log.ReadOnly = true;
        _log.BorderStyle = BorderStyle.None;
        _log.BackColor = UiColors.LogBg;
        _log.ForeColor = Color.FromArgb(229, 231, 242);
        _log.Font = new Font("Consolas", 9.5f);
        _log.DetectUrls = false;
        var logHost = new Panel { Dock = DockStyle.Fill, BackColor = UiColors.LogBg, Padding = new Padding(10) };
        logHost.Controls.Add(_log);

        _lblFile.Dock = DockStyle.Fill;
        _lblFile.TextAlign = ContentAlignment.MiddleLeft;
        _lblFile.Font = new Font("Segoe UI Semibold", 10f);
        _lblFile.ForeColor = UiColors.Ink;
        _lblPercent.Dock = DockStyle.Fill;
        _lblPercent.TextAlign = ContentAlignment.MiddleRight;
        _lblPercent.ForeColor = Color.FromArgb(91, 100, 120);
        var info = new TableLayoutPanel { Dock = DockStyle.Top, Height = 28, ColumnCount = 2, RowCount = 1, BackColor = UiColors.Card };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
        info.Controls.Add(_lblFile, 0, 0);
        info.Controls.Add(_lblPercent, 1, 0);

        _progress.Dock = DockStyle.Top;
        _progress.Height = 12;
        var gap = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = UiColors.Card };

        card.Controls.Add(logHost);
        card.Controls.Add(CenterBar(_btnCancel, 120, 38));
        card.Controls.Add(gap);
        card.Controls.Add(_progress);
        card.Controls.Add(info);
        card.Controls.Add(CardTitle("Tiến trình tải và nhật ký"));
        return card;
    }

    // ---------- Hàm dựng dùng chung ----------

    private static CardPanel NewCard() => new() { Dock = DockStyle.Fill, Margin = new Padding(8) };

    private static Label CardTitle(string text) => new()
    {
        Text = text.ToUpperInvariant(),
        Dock = DockStyle.Top,
        Height = 30,
        TextAlign = ContentAlignment.MiddleCenter,
        BackColor = UiColors.Card,
        ForeColor = UiColors.SoftBlack,
        Font = new Font("Segoe UI Semibold", 9.75f)
    };

    // Một hàng điều khiển nằm ngang; Width = 0 nghĩa là chiếm phần còn lại
    private static TableLayoutPanel Bar(DockStyle dock, int height, params (Control Ctl, int Width)[] cols)
    {
        var t = new TableLayoutPanel
        {
            Dock = dock,
            Height = height,
            ColumnCount = cols.Length,
            RowCount = 1,
            BackColor = UiColors.Card,
            Padding = new Padding(0, 8, 0, 8)
        };
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (var (ctl, w) in cols)
        {
            t.ColumnStyles.Add(w > 0 ? new ColumnStyle(SizeType.Absolute, w) : new ColumnStyle(SizeType.Percent, 100));
            ctl.Dock = DockStyle.Fill;
            ctl.Margin = new Padding(0, 0, 8, 0);
            t.Controls.Add(ctl);
        }
        return t;
    }

    // Một nút nằm giữa thẻ, ở đáy
    private static Panel CenterBar(RoundButton button, int width, int height)
    {
        var p = new Panel { Dock = DockStyle.Bottom, Height = height + 8, BackColor = UiColors.Card };
        button.Size = new Size(width, height);
        p.Controls.Add(button);
        p.Resize += (_, _) => button.Location = new Point((p.Width - button.Width) / 2, p.Height - button.Height);
        return p;
    }

    private static DataGridView NewGrid(params string[] headers)
    {
        var g = new LinedGrid
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BorderStyle = BorderStyle.None,
            BackgroundColor = UiColors.Table,
            GridColor = UiColors.TableLine,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            EnableHeadersVisualStyles = false,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 32,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ScrollBars = ScrollBars.Vertical
        };
        g.RowTemplate.Height = 34;

        var head = g.ColumnHeadersDefaultCellStyle;
        head.BackColor = UiColors.HeadBg;
        head.ForeColor = UiColors.SoftBlack;
        head.Font = new Font("Segoe UI Semibold", 9.5f);
        head.Padding = new Padding(8, 0, 0, 0);
        head.Alignment = DataGridViewContentAlignment.MiddleLeft;
        head.SelectionBackColor = head.BackColor;
        head.SelectionForeColor = head.ForeColor;

        var cell = g.DefaultCellStyle;
        cell.BackColor = UiColors.Table;
        cell.ForeColor = UiColors.Ink;
        cell.Padding = new Padding(8, 0, 0, 0);
        cell.SelectionBackColor = UiColors.Select;
        cell.SelectionForeColor = UiColors.Ink;

        foreach (var h in headers) g.Columns.Add(h, h);
        return g;
    }

    // ---------- Nối với các module ----------

    private void Wire()
    {
        _txtName.Text = _discovery.PeerName;

        _discovery.PeerListUpdated += peers => UI(() => FillPeers(peers));
        _discovery.Log += AppendLog;
        _search.Log += AppendLog;
        _search.LocalFilesUpdated += files => UI(() => FillLocal(files));
        _search.SearchResultsUpdated += results => UI(() => FillResults(results));

        _btnOpen.Click += (_, _) => OpenFolder();
        _btnChoose.Click += async (_, _) => await ChooseFolderAsync();
        _btnSearch.Click += async (_, _) => await RunSearchAsync();
        _txtKeyword.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await RunSearchAsync();
        };
        _btnDownload.Click += async (_, _) => await DownloadSelectedAsync();
        _btnCancel.Click += (_, _) => CancelDownload();

        _txtName.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            CommitName();
        };
        _txtName.Leave += (_, _) => CommitName();

        Shown += (_, _) =>
        {
            _discovery.Start();
            StartTcpServer();   // để máy khác tải được file từ máy này
        };
        FormClosing += (_, _) =>
        {
            _serverCts?.Cancel();
            _discovery.Stop();
        };
    }

    // ---------- TCP server: phục vụ file cho máy khác (dùng TcpTransferService của TV2) ----------

    private CancellationTokenSource? _serverCts;

    private void StartTcpServer()
    {
        _serverCts = new CancellationTokenSource();
        var token = _serverCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                var listener = new TcpListener(IPAddress.Any, AppConfig.DefaultTcpPort);
                await TcpTransferService.RunServerAsync(listener, _search.FindByHash, token);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                AppendLog($"Lỗi: không mở được cổng TCP {AppConfig.DefaultTcpPort} ({ex.Message})");
            }
        });
    }

    private void CommitName()
    {
        var name = _txtName.Text.Trim();
        if (name.Length == 0) { _txtName.Text = _discovery.PeerName; return; }
        _discovery.PeerName = name;
    }

    private void FillLocal(List<SharedFileInfo> files)
    {
        _gridLocal.Rows.Clear();
        foreach (var f in files)
            _gridLocal.Rows.Add(f.FileName, FormatSize(f.FileSize), ShortHash(f.FileHash));
        _gridLocal.ClearSelection();
    }

    private void FillPeers(List<PeerInfo> peers)
    {
        _gridPeers.Rows.Clear();
        foreach (var p in peers)
            _gridPeers.Rows.Add(p.PeerName, p.IpAddress, p.TcpPort);
        _gridPeers.ClearSelection();
    }

    private void FillResults(List<SharedFileInfo> results)
    {
        _results = results;
        _gridResults.Rows.Clear();
        foreach (var f in results)
            _gridResults.Rows.Add(f.FileName, FormatSize(f.FileSize), $"{f.HolderIps.Count()} máy");
    }

    private async Task ChooseFolderAsync()
    {
        using var dlg = new FolderBrowserDialog { Description = "Chọn thư mục để chia sẻ", UseDescriptionForTitle = true };
        if (_folder != null) dlg.InitialDirectory = _folder;
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _folder = dlg.SelectedPath;
        _pillPath.Text = _folder;
        try { await _search.ScanFolderAsync(_folder); }
        catch (Exception ex) { AppendLog($"Lỗi quét thư mục: {ex.Message}"); }
    }

    private void OpenFolder()
    {
        if (_folder == null || !Directory.Exists(_folder))
        {
            MessageBox.Show(this, "Bạn chưa chọn thư mục chia sẻ.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_folder}\"") { UseShellExecute = true });
    }

    private async Task RunSearchAsync()
    {
        var keyword = _txtKeyword.Text.Trim();
        if (keyword.Length == 0) return;
        try { await _search.SearchAsync(keyword); }
        catch (Exception ex) { AppendLog($"Lỗi tìm kiếm: {ex.Message}"); }
    }

    // ---------- Tải file (dùng TcpTransferService của TV2) ----------

    private CancellationTokenSource? _downloadCts;

    private async Task DownloadSelectedAsync()
    {
        if (_downloadCts != null)
        {
            AppendLog("Đang tải một file, hãy đợi xong hoặc bấm Hủy tải.");
            return;
        }

        var row = _gridResults.CurrentRow;
        if (row == null || row.Index < 0 || row.Index >= _results.Count)
        {
            AppendLog("Hãy chọn một file trong kết quả tìm kiếm.");
            return;
        }
        if (_folder == null || !Directory.Exists(_folder))
        {
            MessageBox.Show(this, "Hãy bấm Chọn thư mục... trước. File tải về sẽ được lưu vào thư mục đó.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var file = _results[row.Index];
        var sources = new List<IPEndPoint>();
        foreach (var holder in file.HolderIps)
            if (IPAddress.TryParse(holder?.ToString(), out var ip))
                sources.Add(new IPEndPoint(ip, AppConfig.DefaultTcpPort));
        if (sources.Count == 0)
        {
            AppendLog("Lỗi: không có máy nào đang giữ file này.");
            return;
        }

        // Chỉ lấy tên file, không tin đường dẫn do máy khác gửi
        string destination = UniquePath(Path.Combine(_folder, Path.GetFileName(file.FileName)));

        _downloadCts = new CancellationTokenSource();
        _btnDownload.Enabled = false;
        SetProgress(file.FileName, 0);
        AppendLog($"Bắt đầu tải {file.FileName} từ {sources.Count} máy...");
        var progress = new Progress<int>(percent => SetProgress(file.FileName, percent));
        try
        {
            await TcpTransferService.DownloadMultiSourceAsync(
                sources, file.FileHash, file.FileSize, destination, progress, _downloadCts.Token);
            AppendLog($"Tải xong {Path.GetFileName(destination)}, SHA-256 khớp.");
            await _search.ScanFolderAsync(_folder);   // đưa file mới vào danh sách chia sẻ
        }
        catch (OperationCanceledException)
        {
            AppendLog("Đã hủy tải, không để lại file dở.");
            ResetProgress();
        }
        catch (Exception ex)
        {
            AppendLog($"Lỗi tải file: {ex.Message}");
            ResetProgress();
        }
        finally
        {
            _downloadCts?.Dispose();
            _downloadCts = null;
            _btnDownload.Enabled = true;
        }
    }

    private void CancelDownload()
    {
        if (_downloadCts == null) { AppendLog("Không có lượt tải nào đang chạy."); return; }
        _downloadCts.Cancel();
    }

    private void ResetProgress()
    {
        _lblFile.Text = "Chưa tải file nào";
        _lblPercent.Text = "0%";
        _progress.Value = 0;
    }

    // Nếu file trùng tên thì thêm (1), (2)... để không ghi đè
    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!;
        string name = Path.GetFileNameWithoutExtension(path);
        string ext = Path.GetExtension(path);
        for (int i = 1; ; i++)
        {
            string candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
    }

    // Module tải gọi hàm này để cập nhật thanh tiến trình
    public void SetProgress(string fileName, int percent)
    {
        UI(() =>
        {
            _lblFile.Text = fileName;
            _lblPercent.Text = $"{percent}%";
            _progress.Value = percent;
        });
    }

    // ---------- Tiện ích ----------

    private void UI(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) BeginInvoke(action); else action();
    }

    private void AppendLog(string message) => UI(() =>
    {
        if (_log.TextLength > 60000) _log.Clear();
        var color = message.Contains("Lỗi", StringComparison.OrdinalIgnoreCase) ? Color.FromArgb(252, 165, 165)
            : message.Contains("Cảnh báo") ? Color.FromArgb(252, 211, 77)
            : message.Contains("xong") || message.Contains("khớp") ? Color.FromArgb(110, 231, 183)
            : Color.FromArgb(229, 231, 242);
        AppendColored($"[{DateTime.Now:HH:mm:ss}] ", Color.FromArgb(180, 187, 214));
        AppendColored(message + Environment.NewLine, color);
        _log.ScrollToCaret();
    });

    private void AppendColored(string text, Color color)
    {
        _log.SelectionStart = _log.TextLength;
        _log.SelectionLength = 0;
        _log.SelectionColor = color;
        _log.SelectedText = text;
    }

    private static string ShortHash(string hash) => hash.Length > 16 ? hash[..16] + "…" : hash;

    private static string FormatSize(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB" };
        double v = bytes;
        int i = 0;
        while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{bytes} B" : $"{v:0.#} {units[i]}";
    }
}