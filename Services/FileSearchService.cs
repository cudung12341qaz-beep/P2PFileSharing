using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using P2PFileSharing.Models;
using P2PFileSharing.Network;

namespace P2PFileSharing.Services;

public sealed class FileSearchService : IDisposable
{
    private readonly object _catalogLock = new();
    private readonly object _searchLock = new();
    private readonly SemaphoreSlim _scanGate = new(1, 1);
    private Dictionary<string, SharedFileInfo> _localFiles = new(StringComparer.OrdinalIgnoreCase);
    private SearchState? _currentSearch;
    private UdpDiscoveryService? _discovery;

    public event Action<List<SharedFileInfo>>? LocalFilesUpdated;
    public event Action<List<SharedFileInfo>>? SearchResultsUpdated;
    public event Action<string>? Log;

    public void AttachDiscovery(UdpDiscoveryService discovery)
    {
        ArgumentNullException.ThrowIfNull(discovery);

        if (ReferenceEquals(_discovery, discovery))
            return;

        DetachDiscovery();
        _discovery = discovery;
        discovery.OnSearchPacketReceived += OnSearchPacketReceived;
    }

    public void DetachDiscovery(UdpDiscoveryService? discovery = null)
    {
        if (_discovery == null || (discovery != null && !ReferenceEquals(_discovery, discovery)))
            return;

        _discovery.OnSearchPacketReceived -= OnSearchPacketReceived;
        _discovery = null;

        lock (_searchLock)
            _currentSearch = null;
    }

    public async Task ScanFolderAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            throw new ArgumentException("Hãy chọn thư mục cần chia sẻ.", nameof(folderPath));
        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"Không tìm thấy thư mục: {folderPath}");

        await _scanGate.WaitAsync(cancellationToken);
        try
        {
            Log?.Invoke($"[Chia sẻ] Đang quét và tính SHA-256: {folderPath}");
            var files = await Task.Run(
                () => ScanFolderCoreAsync(Path.GetFullPath(folderPath), cancellationToken),
                cancellationToken);

            var catalog = files.ToDictionary(file => file.LocalPath, StringComparer.OrdinalIgnoreCase);
            lock (_catalogLock)
                _localFiles = catalog;

            LocalFilesUpdated?.Invoke(files);
            Log?.Invoke($"[Chia sẻ] Đã lập chỉ mục {files.Count} file.");
        }
        finally
        {
            _scanGate.Release();
        }
    }

    public async Task SearchAsync(string keyword, CancellationToken cancellationToken = default)
    {
        keyword = keyword?.Trim() ?? string.Empty;
        if (keyword.Length == 0)
            throw new ArgumentException("Từ khóa tìm kiếm không được để trống.", nameof(keyword));
        if (keyword.Length > AppConfig.MaxSearchKeywordLength)
            throw new ArgumentException(
                $"Từ khóa tối đa {AppConfig.MaxSearchKeywordLength} ký tự.",
                nameof(keyword));

        var discovery = _discovery
            ?? throw new InvalidOperationException("Hãy khởi động Discovery trước khi tìm kiếm.");

        var state = new SearchState(
            Guid.NewGuid().ToString("D"),
            DateTime.UtcNow.AddMilliseconds(AppConfig.SearchTimeoutMs));
        lock (_searchLock)
            _currentSearch = state;

        SearchResultsUpdated?.Invoke(new List<SharedFileInfo>());
        Log?.Invoke($"[Tìm kiếm] SearchId={state.SearchId}, từ khóa \"{keyword}\".");

        try
        {
            string payload = JsonSerializer.Serialize(new { Keyword = keyword });
            var peers = discovery.GetActivePeers();
            var packet = new NetworkPacket
            {
                Command = "SEARCH_REQ",
                SearchId = state.SearchId,
                Payload = payload
            };

            foreach (var peer in peers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await discovery.SendToPeerAsync(peer.IpAddress, packet);
                }
                catch (Exception ex)
                {
                    Log?.Invoke($"[Tìm kiếm] Không gửi được tới {peer.IpAddress}: {ex.Message}");
                }
            }

            TimeSpan remaining = state.DeadlineUtc - DateTime.UtcNow;
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining, cancellationToken);

            List<SharedFileInfo> results;
            lock (_searchLock)
            {
                results = ReferenceEquals(_currentSearch, state)
                    ? SnapshotResults(state)
                    : new List<SharedFileInfo>();

                if (ReferenceEquals(_currentSearch, state))
                    _currentSearch = null;
            }

            SearchResultsUpdated?.Invoke(results);
            Log?.Invoke($"[Tìm kiếm] Hết thời gian chờ {AppConfig.SearchTimeoutMs} ms; nhận {results.Count} kết quả.");
        }
        finally
        {
            lock (_searchLock)
            {
                if (ReferenceEquals(_currentSearch, state))
                    _currentSearch = null;
            }
        }
    }

    private async Task<List<SharedFileInfo>> ScanFolderCoreAsync(
        string root,
        CancellationToken cancellationToken)
    {
        var pendingDirectories = new Stack<string>();
        var filePaths = new List<string>();
        var files = new List<SharedFileInfo>();
        pendingDirectories.Push(root);

        while (pendingDirectories.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string directory = pendingDirectories.Pop();

            try
            {
                filePaths.AddRange(Directory.EnumerateFiles(directory));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log?.Invoke($"[Chia sẻ] Không thể liệt kê '{directory}': {ex.Message}");
            }

            try
            {
                foreach (string childDirectory in Directory.EnumerateDirectories(directory))
                {
                    try
                    {
                        if ((File.GetAttributes(childDirectory) & FileAttributes.ReparsePoint) == 0)
                            pendingDirectories.Push(childDirectory);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        Log?.Invoke($"[Chia sẻ] Bỏ qua thư mục '{childDirectory}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log?.Invoke($"[Chia sẻ] Không thể quét thư mục con của '{directory}': {ex.Message}");
            }
        }

        foreach (string path in filePaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    continue;

                await using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    64 * 1024,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);

                long fileSize = stream.Length;
                byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken);
                files.Add(new SharedFileInfo
                {
                    FileHash = Convert.ToHexString(hash).ToLowerInvariant(),
                    FileName = Path.GetFileName(path),
                    FileSize = fileSize,
                    TotalChunks = GetTotalChunks(fileSize),
                    LocalPath = path
                });
            }
            catch (Exception ex) when (
                ex is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or OverflowException)
            {
                Log?.Invoke($"[Chia sẻ] Không thể đọc '{path}': {ex.Message}");
            }
        }

        return files
            .OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void OnSearchPacketReceived(NetworkPacket packet, string senderIp)
    {
        if (packet.Command == "SEARCH_REQ")
        {
            _ = RespondToSearchAsync(packet, senderIp);
            return;
        }

        if (packet.Command == "SEARCH_RES")
            ReceiveSearchResponse(packet, senderIp);
    }

    private async Task RespondToSearchAsync(NetworkPacket packet, string senderIp)
    {
        try
        {
            UdpDiscoveryService? discovery = _discovery;
            if (discovery == null || !IsKnownPeer(discovery, packet, senderIp))
                return;

            if (!Guid.TryParse(packet.SearchId, out _))
            {
                Log?.Invoke($"[Tìm kiếm] Bỏ SEARCH_REQ có SearchId không hợp lệ từ {senderIp}.");
                return;
            }

            using JsonDocument request = JsonDocument.Parse(packet.Payload);
            if (!request.RootElement.TryGetProperty("Keyword", out JsonElement keywordElement)
                || keywordElement.ValueKind != JsonValueKind.String)
            {
                Log?.Invoke($"[Tìm kiếm] Bỏ SEARCH_REQ thiếu từ khóa từ {senderIp}.");
                return;
            }

            string keyword = keywordElement.GetString()?.Trim() ?? string.Empty;
            if (keyword.Length == 0 || keyword.Length > AppConfig.MaxSearchKeywordLength)
            {
                Log?.Invoke($"[Tìm kiếm] Bỏ SEARCH_REQ có từ khóa không hợp lệ từ {senderIp}.");
                return;
            }

            List<SharedFileInfo> matches;
            lock (_catalogLock)
            {
                matches = _localFiles.Values
                    .Where(file => file.FileName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (matches.Count == 0)
                return;

            List<NetworkPacket> fragments = CreateSearchResponseFragments(packet.SearchId, matches);
            foreach (NetworkPacket fragment in fragments)
                await discovery.SendToPeerAsync(senderIp, fragment);

            Log?.Invoke($"[Tìm kiếm] Trả {matches.Count} kết quả cho {senderIp}.");
        }
        catch (Exception ex)
        {
            Log?.Invoke($"[Tìm kiếm] Không thể xử lý yêu cầu từ {senderIp}: {ex.Message}");
        }
    }

    private void ReceiveSearchResponse(NetworkPacket packet, string senderIp)
    {
        if (!IPAddress.TryParse(senderIp, out _)
            || string.IsNullOrWhiteSpace(packet.SenderPeerId)
            || packet.PartCount is < 1 or > AppConfig.MaxSearchResponseParts
            || packet.PartIndex < 0
            || packet.PartIndex >= packet.PartCount)
        {
            Log?.Invoke($"[Tìm kiếm] Bỏ SEARCH_RES không hợp lệ từ {senderIp}.");
            return;
        }

        UdpDiscoveryService? discovery = _discovery;
        if (discovery == null
            || !IsKnownPeer(discovery, packet, senderIp))
            return;

        byte[] part;
        try
        {
            part = Convert.FromBase64String(packet.Payload);
        }
        catch (FormatException)
        {
            Log?.Invoke($"[Tìm kiếm] Bỏ mảnh SEARCH_RES sai Base64 từ {senderIp}.");
            return;
        }

        if (part.Length > AppConfig.SearchResponseFragmentBytes)
        {
            Log?.Invoke($"[Tìm kiếm] Bỏ mảnh SEARCH_RES quá lớn từ {senderIp}.");
            return;
        }

        byte[]? completePayload = null;
        SearchState? state;
        lock (_searchLock)
        {
            state = _currentSearch;
            if (state == null
                || state.DeadlineUtc <= DateTime.UtcNow
                || !string.Equals(state.SearchId, packet.SearchId, StringComparison.Ordinal))
                return;

            if (state.CompletedPeers.Contains(packet.SenderPeerId))
                return;

            if (!state.Assemblies.TryGetValue(packet.SenderPeerId, out SearchResponseAssembly? assembly))
            {
                assembly = new SearchResponseAssembly(packet.PartCount);
                state.Assemblies.Add(packet.SenderPeerId, assembly);
            }

            if (assembly.Parts.Length != packet.PartCount)
            {
                state.Assemblies.Remove(packet.SenderPeerId);
                Log?.Invoke($"[Tìm kiếm] Bỏ chuỗi mảnh không đồng nhất từ {senderIp}.");
                return;
            }

            if (assembly.Parts[packet.PartIndex] != null)
                return;

            assembly.Parts[packet.PartIndex] = part;
            assembly.TotalBytes += part.Length;
            if (assembly.TotalBytes > AppConfig.SearchResponseFragmentBytes * AppConfig.MaxSearchResponseParts)
            {
                state.Assemblies.Remove(packet.SenderPeerId);
                Log?.Invoke($"[Tìm kiếm] Chuỗi phản hồi từ {senderIp} vượt giới hạn.");
                return;
            }

            if (assembly.Parts.All(item => item != null))
            {
                completePayload = new byte[assembly.TotalBytes];
                int offset = 0;
                foreach (byte[]? item in assembly.Parts)
                {
                    byte[] partBytes = item
                        ?? throw new InvalidOperationException("Thiếu mảnh trong phản hồi tìm kiếm hoàn chỉnh.");
                    Buffer.BlockCopy(partBytes, 0, completePayload, offset, partBytes.Length);
                    offset += partBytes.Length;
                }

                state.Assemblies.Remove(packet.SenderPeerId);
                state.CompletedPeers.Add(packet.SenderPeerId);
            }
        }

        if (completePayload != null && state != null)
            AddSearchResponseFiles(state, packet.SenderPeerId, senderIp, completePayload);
    }

    private void AddSearchResponseFiles(
        SearchState state,
        string senderPeerId,
        string senderIp,
        byte[] payload)
    {
        List<SharedFileInfo> responseFiles;
        try
        {
            using JsonDocument document = JsonDocument.Parse(payload);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                throw new JsonException("Danh sách file trong SEARCH_RES không hợp lệ.");

            responseFiles = new List<SharedFileInfo>();
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                if (!TryReadSearchResultFile(element, out SharedFileInfo file))
                {
                    Log?.Invoke($"[Tìm kiếm] Bỏ metadata file không hợp lệ từ {senderIp}.");
                    continue;
                }

                responseFiles.Add(file);
            }
        }
        catch (JsonException ex)
        {
            Log?.Invoke($"[Tìm kiếm] SEARCH_RES sai định dạng từ {senderIp}: {ex.Message}");
            return;
        }

        List<SharedFileInfo>? snapshot = null;
        lock (_searchLock)
        {
            if (!ReferenceEquals(_currentSearch, state)
                || state.DeadlineUtc <= DateTime.UtcNow
                || !state.CompletedPeers.Contains(senderPeerId))
                return;

            foreach (SharedFileInfo file in responseFiles)
            {
                if (state.Results.TryGetValue(file.FileHash, out SharedFileInfo? existing))
                {
                    if (existing.FileSize != file.FileSize || existing.TotalChunks != file.TotalChunks)
                    {
                        Log?.Invoke($"[Tìm kiếm] Bỏ metadata không nhất quán cho hash {file.FileHash}.");
                        continue;
                    }

                    if (!existing.HolderIps.Contains(senderIp, StringComparer.OrdinalIgnoreCase))
                        existing.HolderIps.Add(senderIp);
                }
                else
                {
                    file.HolderIps.Add(senderIp);
                    state.Results.Add(file.FileHash, file);
                }
            }

            snapshot = SnapshotResults(state);
        }

        SearchResultsUpdated?.Invoke(snapshot);
    }

    private static bool TryReadSearchResultFile(JsonElement element, out SharedFileInfo file)
    {
        file = null!;
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("FileHash", out JsonElement hashElement)
            || hashElement.ValueKind != JsonValueKind.String
            || !element.TryGetProperty("FileName", out JsonElement nameElement)
            || nameElement.ValueKind != JsonValueKind.String
            || !element.TryGetProperty("FileSize", out JsonElement sizeElement)
            || !sizeElement.TryGetInt64(out long fileSize)
            || !element.TryGetProperty("TotalChunks", out JsonElement chunksElement)
            || !chunksElement.TryGetInt32(out int totalChunks)
            || fileSize < 0)
            return false;

        string fileHash = hashElement.GetString() ?? string.Empty;
        string fileName = nameElement.GetString() ?? string.Empty;
        int expectedChunks;
        try
        {
            expectedChunks = GetTotalChunks(fileSize);
        }
        catch (OverflowException)
        {
            return false;
        }

        if (!IsSha256(fileHash)
            || fileName.Length == 0
            || fileName.Length > 255
            || !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)
            || totalChunks != expectedChunks)
            return false;

        file = new SharedFileInfo
        {
            FileHash = fileHash.ToLowerInvariant(),
            FileName = fileName,
            FileSize = fileSize,
            TotalChunks = totalChunks
        };
        return true;
    }

    private static List<NetworkPacket> CreateSearchResponseFragments(
        string searchId,
        List<SharedFileInfo> files)
    {
        byte[] data = JsonSerializer.SerializeToUtf8Bytes(files.Select(file => new
        {
            file.FileHash,
            file.FileName,
            file.FileSize,
            file.TotalChunks
        }));

        int partCount = (data.Length + AppConfig.SearchResponseFragmentBytes - 1)
            / AppConfig.SearchResponseFragmentBytes;
        if (partCount > AppConfig.MaxSearchResponseParts)
            throw new InvalidOperationException("Kết quả tìm kiếm vượt giới hạn kích thước phản hồi UDP.");

        var packets = new List<NetworkPacket>(partCount);
        for (int partIndex = 0; partIndex < partCount; partIndex++)
        {
            int offset = partIndex * AppConfig.SearchResponseFragmentBytes;
            int length = Math.Min(AppConfig.SearchResponseFragmentBytes, data.Length - offset);
            byte[] part = new byte[length];
            Buffer.BlockCopy(data, offset, part, 0, length);

            packets.Add(new NetworkPacket
            {
                Command = "SEARCH_RES",
                SearchId = searchId,
                PartIndex = partIndex,
                PartCount = partCount,
                Payload = Convert.ToBase64String(part)
            });
        }

        return packets;
    }

    private static int GetTotalChunks(long fileSize)
    {
        long chunks = fileSize / AppConfig.ChunkSize
            + (fileSize % AppConfig.ChunkSize == 0 ? 0 : 1);
        return checked((int)chunks);
    }

    private static bool IsSha256(string hash) =>
        hash.Length == 64 && hash.All(Uri.IsHexDigit);

    private static bool IsKnownPeer(UdpDiscoveryService discovery, NetworkPacket packet, string senderIp) =>
        discovery.GetActivePeers().Any(peer =>
            peer.PeerId == packet.SenderPeerId
            && peer.IpAddress == senderIp
            && peer.TcpPort == packet.TcpPort);

    private static List<SharedFileInfo> SnapshotResults(SearchState state) =>
        state.Results.Values
            .OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .Select(file => new SharedFileInfo
            {
                FileHash = file.FileHash,
                FileName = file.FileName,
                FileSize = file.FileSize,
                TotalChunks = file.TotalChunks,
                HolderIps = new List<string>(file.HolderIps)
            })
            .ToList();

    public void Dispose()
    {
        DetachDiscovery();
        _scanGate.Dispose();
    }

    private sealed class SearchState(string searchId, DateTime deadlineUtc)
    {
        public string SearchId { get; } = searchId;
        public DateTime DeadlineUtc { get; } = deadlineUtc;
        public Dictionary<string, SharedFileInfo> Results { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SearchResponseAssembly> Assemblies { get; } = new(StringComparer.Ordinal);
        public HashSet<string> CompletedPeers { get; } = new(StringComparer.Ordinal);
    }

    private sealed class SearchResponseAssembly(int partCount)
    {
        public byte[]?[] Parts { get; } = new byte[partCount][];
        public int TotalBytes { get; set; }
    }
}
