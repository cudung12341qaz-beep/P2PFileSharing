using P2PFileSharing.Models;

namespace P2PFileSharing.Services;

// Lớp nối: cho giao diện dùng code tìm kiếm của TV3
public class FileSearchAdapter : IFileSearchService
{
    private readonly FileSearchService _search = new();
    private volatile List<SharedFileInfo> _local = new();

    public event Action<List<SharedFileInfo>>? LocalFilesUpdated;
    public event Action<List<SharedFileInfo>>? SearchResultsUpdated;
    public event Action<string>? Log;

    public FileSearchAdapter(UdpDiscoveryAdapter discovery)
    {
        discovery.Started += _search.AttachDiscovery;
        _search.LocalFilesUpdated += files => { _local = files; LocalFilesUpdated?.Invoke(files); };
        _search.SearchResultsUpdated += results => SearchResultsUpdated?.Invoke(results);
        _search.Log += message => Log?.Invoke(message);
    }

    public Task ScanFolderAsync(string folderPath) => _search.ScanFolderAsync(folderPath);
    public Task SearchAsync(string keyword) => _search.SearchAsync(keyword);

    // TCP server dùng hàm này để tìm file khi máy khác xin tải
    public SharedFileInfo? FindByHash(string hash) =>
        _local.FirstOrDefault(f => f.FileHash.Equals(hash, StringComparison.OrdinalIgnoreCase));
}