using System.Net;
using System.Net.Sockets;
using P2PFileSharing.Models;
using P2PFileSharing.Network;

namespace P2PFileSharing.Services;

// Lớp nối: cho giao diện dùng code truyền file của TV2
public class TcpTransferAdapter(Func<string, SharedFileInfo?> findSharedFile) : ITransferService
{
    private CancellationTokenSource? _server;

    public event Action<string>? Log;

    public void StartServer()
    {
        if (_server != null) return;
        var listener = new TcpListener(IPAddress.Any, AppConfig.DefaultTcpPort);
        try { listener.Start(); }
        catch (SocketException ex)
        {
            Log?.Invoke($"Không mở được cổng TCP {AppConfig.DefaultTcpPort}: {ex.Message}");
            return;
        }

        _server = new CancellationTokenSource();
        var token = _server.Token;
        _ = Task.Run(() => TcpTransferService.RunServerAsync(listener, findSharedFile, token));
        Log?.Invoke($"TCP Server đang lắng nghe cổng {AppConfig.DefaultTcpPort}.");
    }

    public void StopServer()
    {
        _server?.Cancel();
        _server = null;
    }

    public async Task<bool> DownloadFileAsync(SharedFileInfo file, string saveFolder,
        IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        try
        {
            var sources = file.HolderIps
                .Select(ip => new IPEndPoint(IPAddress.Parse(ip), AppConfig.DefaultTcpPort))
                .ToList();

            // TV2 báo phần trăm, giao diện cần số mảnh
            int total = TcpTransferService.CalculateTotalChunks(file.FileSize);
            var percent = new Progress<int>(p =>
                progress.Report(((int)Math.Ceiling(p * total / 100.0), total)));

            string path = FreePath(saveFolder, file.FileName);
            await TcpTransferService.DownloadMultiSourceAsync(
                sources, file.FileHash, file.FileSize, path, percent, ct);
            Log?.Invoke($"Đã lưu: {path}");
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log?.Invoke($"Lỗi tải: {ex.Message}");
            return false;
        }
    }

    // Trùng tên thì thêm (1), (2)... để không ghi đè
    private static string FreePath(string folder, string fileName)
    {
        string name = Path.GetFileName(fileName);   // chặn đường dẫn lạ từ máy khác
        string path = Path.Combine(folder, name);
        for (int i = 1; File.Exists(path); i++)
            path = Path.Combine(folder,
                $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
        return path;
    }
}