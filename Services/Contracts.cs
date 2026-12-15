using P2PFileSharing.Models;

namespace P2PFileSharing.Services;

public interface IDiscoveryService
{
    string LocalIp { get; }
    string PeerName { get; set; }
    event Action<List<PeerInfo>>? PeerListUpdated;
    event Action<string>? Log;
    void Start();
    void Stop();
    List<PeerInfo> GetActivePeers();
}

public interface IFileSearchService
{
    event Action<List<SharedFileInfo>>? LocalFilesUpdated;
    event Action<List<SharedFileInfo>>? SearchResultsUpdated;
    event Action<string>? Log;
    Task ScanFolderAsync(string folderPath);
    Task SearchAsync(string keyword);
}

public interface ITransferService
{
    event Action<string>? Log;
    void StartServer();
    void StopServer();
    Task<bool> DownloadFileAsync(SharedFileInfo file, string saveFolder,
        IProgress<(int Done, int Total)> progress, CancellationToken ct);
}