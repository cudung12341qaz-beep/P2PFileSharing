using P2PFileSharing.Services;
using P2PFileSharing.Services.Mock;

namespace P2PFileSharing
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            IDiscoveryService discovery = new MockDiscoveryService();
            IFileSearchService search = new MockFileSearchService();
            ITransferService transfer = new MockTransferService();

            Application.Run(new MainForm(discovery, search, transfer));
        }
    }
}