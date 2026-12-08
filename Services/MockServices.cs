using P2PFileSharing.Models;

namespace P2PFileSharing.Services.Mock;

public class MockDiscoveryService : IDiscoveryService
{
    private System.Threading.Timer? _timer;
    private readonly List<PeerInfo> _peers = new();
    private int _tick;

    public string LocalIp => "192.168.1.15";
    public string PeerName { get; set; } = Environment.MachineName;
    public event Action<List<PeerInfo>>? PeerListUpdated;
    public event Action<string>? Log;

    public void Start()
    {
        _peers.Add(new PeerInfo { PeerName = "Laptop_ThanhV2", IpAddress = "192.168.1.18", TcpPort = 9999, LastSeen = DateTime.Now });
        _peers.Add(new PeerInfo { PeerName = "PC_ThanhV3", IpAddress = "192.168.1.22", TcpPort = 9999, LastSeen = DateTime.Now });
        Log?.Invoke("Mock Discovery đã chạy (dữ liệu giả).");

        // Timer chạy ở LUỒNG NỀN, giống code mạng thật
        _timer = new System.Threading.Timer(_ =>
        {
            _tick++;
            if (_tick == 3)
                _peers.Add(new PeerInfo { PeerName = "VM_Test", IpAddress = "192.168.1.30", TcpPort = 9999, LastSeen = DateTime.Now });
            if (_tick == 6 && _peers.Count > 2)
                _peers.RemoveAt(_peers.Count - 1);
            PeerListUpdated?.Invoke(GetActivePeers());
        }, null, 500, 5000);
    }

    public void Stop() => _timer?.Dispose();
    public List<PeerInfo> GetActivePeers() => new(_peers);
}

public class MockFileSearchService : IFileSearchService
{
    public event Action<List<SharedFileInfo>>? LocalFilesUpdated;
    public event Action<List<SharedFileInfo>>? SearchResultsUpdated;
    public event Action<string>? Log;

    private readonly List<SharedFileInfo> _network = new()
    {
        new() { FileHash = "A1B2C3D4E5F60718", FileName = "giao_trinh_c_sharp.pdf", FileSize = 5 * 1048576L, TotalChunks = 5, HolderIps = new() { "192.168.1.18", "192.168.1.22" } },
        new() { FileHash = "9F8E7D6C5B4A3921", FileName = "baocao_ltm.docx", FileSize = 3 * 1048576L, TotalChunks = 3, HolderIps = new() { "192.168.1.18" } },
        new() { FileHash = "1122334455667788", FileName = "demo_video.mp4", FileSize = 45 * 1048576L, TotalChunks = 45, HolderIps = new() { "192.168.1.22" } },
    };

    public async Task ScanFolderAsync(string folderPath)
    {
        Log?.Invoke($"Đang quét thư mục {folderPath} ...");
        var list = await Task.Run(() =>
        {
            Thread.Sleep(800);
            return Directory.GetFiles(folderPath).Select(p =>
            {
                var fi = new FileInfo(p);
                return new SharedFileInfo
                {
                    FileName = fi.Name,
                    FileSize = fi.Length,
                    LocalPath = p,
                    TotalChunks = (int)Math.Ceiling(fi.Length / 1048576.0),
                    FileHash = Math.Abs(fi.Name.GetHashCode()).ToString("X8").PadRight(16, '0'),
                    HolderIps = new()
                };
            }).ToList();
        });
        LocalFilesUpdated?.Invoke(list);
    }

    public async Task SearchAsync(string keyword)
    {
        await Task.Delay(600);
        var hit = _network
            .Where(f => f.FileName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();
        SearchResultsUpdated?.Invoke(hit);
    }
}

public class MockTransferService : ITransferService
{
    public event Action<string>? Log;
    public void StartServer() => Log?.Invoke("TCP Server đang lắng nghe cổng 9999 (giả).");
    public void StopServer() { }

    public async Task<bool> DownloadFileAsync(SharedFileInfo file, string saveFolder,
        IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        int n = Math.Max(1, file.HolderIps.Count);
        for (int k = 0; k < file.TotalChunks; k++)
        {
            await Task.Delay(400, ct);
            Log?.Invoke($"Tải mảnh {k} từ {file.HolderIps[k % n]} xong");
            progress.Report((k + 1, file.TotalChunks));
        }
        Log?.Invoke("Kiểm tra SHA-256: KHỚP (giả).");
        return true;
    }
}