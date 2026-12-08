using P2PFileSharing.Services;

namespace P2PFileSharing
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            var discovery = new UdpDiscoveryAdapter();
            var search = new FileSearchAdapter(discovery);
            var transfer = new TcpTransferAdapter(search.FindByHash);

            Application.Run(new MainForm(discovery, search, transfer));
        }
    }
}