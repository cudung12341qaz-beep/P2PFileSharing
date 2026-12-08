using System.Net.NetworkInformation;
using P2PFileSharing.Models;
using P2PFileSharing.Network;

namespace P2PFileSharing.Services;

// Lớp nối: cho giao diện dùng code tìm máy của TV1
public class UdpDiscoveryAdapter : IDiscoveryService
{
    private readonly NetworkAdapterOption? _adapter = PickAdapter();
    private UdpDiscoveryService? _udp;
    private string _name = Environment.MachineName;

    public event Action<List<PeerInfo>>? PeerListUpdated;
    public event Action<string>? Log;
    public event Action<UdpDiscoveryService>? Started;   // MỚI

    public string LocalIp => _adapter?.IpAddress.ToString() ?? "(không có mạng)";

    public string PeerName
    {
        get => _name;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value == _name) return;
            _name = value;
            if (_udp != null) { Stop(); Start(); }   // phát lại bằng tên mới
        }
    }

    public void Start()
    {
        if (_udp != null) return;
        if (_adapter == null)
        {
            Log?.Invoke("Không tìm thấy mạng. Hãy kết nối Wi-Fi rồi mở lại app.");
            return;
        }

        var udp = new UdpDiscoveryService(_name, AppConfig.DefaultTcpPort, _adapter);
        udp.OnPeerListChanged += peers => PeerListUpdated?.Invoke(peers);
        udp.OnLog += message => Log?.Invoke(message);

        try { udp.Start(); _udp = udp; Started?.Invoke(udp); }   // MỚI
        catch (Exception ex)
        {
            udp.Dispose();
            Log?.Invoke($"Lỗi khởi động tìm máy: {ex.Message}");
        }
    }

    public void Stop()
    {
        var udp = _udp;
        if (udp == null) return;
        _udp = null;
        Task.Run(() => udp.StopAsync()).Wait(1000);   // chờ gửi BYE
        udp.Dispose();
    }

    public List<PeerInfo> GetActivePeers() => _udp?.GetActivePeers() ?? new();

    // Ưu tiên card mạng có gateway (Wi-Fi/LAN thật, tránh card máy ảo)
    private static NetworkAdapterOption? PickAdapter()
    {
        var withGateway = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.GetIPProperties().GatewayAddresses.Count > 0)
            .Select(n => n.Name)
            .ToHashSet();
        var all = NetworkHelper.GetAvailableAdapters();
        return all.FirstOrDefault(a => withGateway.Contains(a.Name)) ?? all.FirstOrDefault();
    }
}