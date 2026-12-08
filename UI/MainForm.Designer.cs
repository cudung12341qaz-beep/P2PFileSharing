#nullable enable
namespace P2PFileSharing;

partial class MainForm
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        pnlHeader = new Panel();
        lblPeerName = new Label();
        txtPeerName = new TextBox();
        lblNetInfo = new Label();
        tlpMain = new TableLayoutPanel();
        grpShared = new GroupBox();
        lvShared = new ListView();
        pnlShareTop = new Panel();
        btnChooseFolder = new Button();
        lblFolder = new Label();
        grpPeers = new GroupBox();
        lvPeers = new ListView();
        grpSearch = new GroupBox();
        lvResults = new ListView();
        pnlSearchBottom = new Panel();
        btnDownload = new Button();
        pnlSearchTop = new Panel();
        lblKeyword = new Label();
        txtKeyword = new TextBox();
        btnSearch = new Button();
        grpProgress = new GroupBox();
        txtLog = new TextBox();
        lblProgress = new Label();
        progressBar = new ProgressBar();
        lblCurrentFile = new Label();
        btnOpenFolder = new Button();
        btnCancel = new Button();
        statusStrip = new StatusStrip();
        lblStatusState = new ToolStripStatusLabel();
        lblStatusPeers = new ToolStripStatusLabel();
        lblStatusFiles = new ToolStripStatusLabel();

        SuspendLayout();

        // ---------- Thanh trên cùng ----------
        pnlHeader.Dock = DockStyle.Top;
        pnlHeader.Height = 44;
        pnlHeader.BackColor = Color.FromArgb(235, 242, 252);
        pnlHeader.Controls.Add(lblPeerName);
        pnlHeader.Controls.Add(txtPeerName);
        pnlHeader.Controls.Add(lblNetInfo);

        lblPeerName.Text = "Tên máy:";
        lblPeerName.AutoSize = true;
        lblPeerName.Location = new Point(12, 14);

        txtPeerName.Location = new Point(75, 10);
        txtPeerName.Width = 170;

        lblNetInfo.AutoSize = true;
        lblNetInfo.Location = new Point(265, 14);
        lblNetInfo.Text = "IP LAN: ...   Cổng UDP: 8888   TCP: 9999";

        // ---------- Lưới 2x2 = 4 khu vực ----------
        tlpMain.Dock = DockStyle.Fill;
        tlpMain.ColumnCount = 2;
        tlpMain.RowCount = 2;
        tlpMain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tlpMain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tlpMain.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        tlpMain.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        tlpMain.Padding = new Padding(6);
        tlpMain.Controls.Add(grpShared, 0, 0);
        tlpMain.Controls.Add(grpPeers, 1, 0);
        tlpMain.Controls.Add(grpSearch, 0, 1);
        tlpMain.Controls.Add(grpProgress, 1, 1);

        // ---------- Khu vực 1: thư mục chia sẻ ----------
        grpShared.Text = "1. THƯ MỤC ĐANG CHIA SẺ CỦA TÔI";
        grpShared.Dock = DockStyle.Fill;
        grpShared.Controls.Add(lvShared);
        grpShared.Controls.Add(pnlShareTop);

        pnlShareTop.Dock = DockStyle.Top;
        pnlShareTop.Height = 36;
        pnlShareTop.Controls.Add(lblFolder);
        pnlShareTop.Controls.Add(btnChooseFolder);
        pnlShareTop.Controls.Add(btnOpenFolder);

        btnOpenFolder.Text = "Mở thư mục";
        btnOpenFolder.Dock = DockStyle.Right;
        btnOpenFolder.Width = 100;

        btnChooseFolder.Text = "Chọn thư mục...";
        btnChooseFolder.Dock = DockStyle.Left;
        btnChooseFolder.Width = 120;

        lblFolder.Dock = DockStyle.Fill;
        lblFolder.TextAlign = ContentAlignment.MiddleLeft;
        lblFolder.Padding = new Padding(6, 0, 0, 0);
        lblFolder.Text = "(chưa chọn)";

        ConfigureList(lvShared);
        lvShared.Columns.Add("Tên file", 190);
        lvShared.Columns.Add("Kích cỡ", 80);
        lvShared.Columns.Add("Mã SHA-256", 130);

        // ---------- Khu vực 2: máy đang online ----------
        grpPeers.Text = "2. CÁC MÁY TRẠM ĐANG ONLINE (LAN PEERS)";
        grpPeers.Dock = DockStyle.Fill;
        grpPeers.Controls.Add(lvPeers);

        ConfigureList(lvPeers);
        lvPeers.Columns.Add("Tên máy", 160);
        lvPeers.Columns.Add("Địa chỉ IP", 120);
        lvPeers.Columns.Add("TCP", 60);

        // ---------- Khu vực 3: tìm kiếm và tải ----------
        grpSearch.Text = "3. TÌM KIẾM && TẢI FILE TRÊN MẠNG P2P";
        grpSearch.Dock = DockStyle.Fill;
        grpSearch.Controls.Add(lvResults);
        grpSearch.Controls.Add(pnlSearchBottom);
        grpSearch.Controls.Add(pnlSearchTop);

        pnlSearchTop.Dock = DockStyle.Top;
        pnlSearchTop.Height = 36;
        pnlSearchTop.Controls.Add(lblKeyword);
        pnlSearchTop.Controls.Add(txtKeyword);
        pnlSearchTop.Controls.Add(btnSearch);

        lblKeyword.Text = "Từ khóa:";
        lblKeyword.AutoSize = true;
        lblKeyword.Location = new Point(6, 11);
        txtKeyword.Location = new Point(66, 7);
        txtKeyword.Width = 190;
        btnSearch.Text = "Tìm kiếm";
        btnSearch.Location = new Point(264, 5);
        btnSearch.Width = 90;

        pnlSearchBottom.Dock = DockStyle.Bottom;
        pnlSearchBottom.Height = 40;
        pnlSearchBottom.Controls.Add(btnDownload);

        btnDownload.Text = "TẢI FILE VỀ";
        btnDownload.Dock = DockStyle.Right;
        btnDownload.Width = 130;
        btnDownload.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

        ConfigureList(lvResults);
        lvResults.MultiSelect = false;
        lvResults.Columns.Add("Tên file", 200);
        lvResults.Columns.Add("K.Cỡ", 80);
        lvResults.Columns.Add("Nguồn", 80);

        // ---------- Khu vực 4: tiến trình và nhật ký ----------
        grpProgress.Text = "4. TIẾN TRÌNH TẢI && NHẬT KÝ HỆ THỐNG";
        grpProgress.Dock = DockStyle.Fill;
        grpProgress.Controls.Add(txtLog);
        grpProgress.Controls.Add(btnCancel);

        btnCancel.Text = "Hủy tải";
        btnCancel.Dock = DockStyle.Bottom;
        btnCancel.Height = 28;
        btnCancel.Enabled = false;
        grpProgress.Controls.Add(lblProgress);
        grpProgress.Controls.Add(progressBar);
        grpProgress.Controls.Add(lblCurrentFile);

        lblCurrentFile.Dock = DockStyle.Top;
        lblCurrentFile.Height = 22;
        lblCurrentFile.Text = "Đang tải: (không có)";
        lblCurrentFile.TextAlign = ContentAlignment.MiddleLeft;

        progressBar.Dock = DockStyle.Top;
        progressBar.Height = 22;
        progressBar.Minimum = 0;
        progressBar.Maximum = 100;

        lblProgress.Dock = DockStyle.Top;
        lblProgress.Height = 22;
        lblProgress.Text = "0% (0/0 mảnh)";
        lblProgress.TextAlign = ContentAlignment.MiddleLeft;

        txtLog.Dock = DockStyle.Fill;
        txtLog.Multiline = true;
        txtLog.ReadOnly = true;
        txtLog.ScrollBars = ScrollBars.Vertical;
        txtLog.BackColor = Color.White;
        txtLog.Font = new Font("Consolas", 9F);

        // ---------- Cửa sổ chính ----------
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1000, 640);
        MinimumSize = new Size(900, 560);
        Controls.Add(tlpMain);
        Controls.Add(pnlHeader);
        statusStrip.Items.AddRange(new ToolStripItem[] { lblStatusState, lblStatusPeers, lblStatusFiles });
        lblStatusState.Text = "Đang khởi động...";
        lblStatusState.Spring = true;
        lblStatusState.TextAlign = ContentAlignment.MiddleLeft;
        lblStatusPeers.Text = "Máy online: 0";
        lblStatusFiles.Text = "File chia sẻ: 0";
        Controls.Add(statusStrip);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "ỨNG DỤNG CHIA SẺ FILE NGANG HÀNG (P2P FILE SHARING) - NHÓM 12";
        ResumeLayout(false);
    }

    private static void ConfigureList(ListView lv)
    {
        lv.Dock = DockStyle.Fill;
        lv.View = View.Details;
        lv.FullRowSelect = true;
        lv.GridLines = true;
        lv.HideSelection = false;
    }

    private Panel pnlHeader = null!;
    private Label lblPeerName = null!;
    private TextBox txtPeerName = null!;
    private Label lblNetInfo = null!;
    private TableLayoutPanel tlpMain = null!;
    private GroupBox grpShared = null!;
    private ListView lvShared = null!;
    private Panel pnlShareTop = null!;
    private Button btnChooseFolder = null!;
    private Label lblFolder = null!;
    private GroupBox grpPeers = null!;
    private ListView lvPeers = null!;
    private GroupBox grpSearch = null!;
    private ListView lvResults = null!;
    private Panel pnlSearchBottom = null!;
    private Button btnDownload = null!;
    private Panel pnlSearchTop = null!;
    private Label lblKeyword = null!;
    private TextBox txtKeyword = null!;
    private Button btnSearch = null!;
    private GroupBox grpProgress = null!;
    private TextBox txtLog = null!;
    private Label lblProgress = null!;
    private ProgressBar progressBar = null!;
    private Label lblCurrentFile = null!;
    private Button btnOpenFolder = null!;
    private Button btnCancel = null!;
    private StatusStrip statusStrip = null!;
    private ToolStripStatusLabel lblStatusState = null!;
    private ToolStripStatusLabel lblStatusPeers = null!;
    private ToolStripStatusLabel lblStatusFiles = null!;
}