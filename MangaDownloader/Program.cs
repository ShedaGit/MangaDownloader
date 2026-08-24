using System.Globalization;
using System.Text;
using MangaDownloader.Sites;

namespace MangaDownloader
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            using var cts = new CancellationTokenSource();
            var token = cts.Token;

            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            using var httpClient = new HttpClient();

            var options = ConfigurationLoader.Load(args);

            var downloadService = new MangaLibDownloadService(httpClient, options);

            await downloadService.DownloadAsync(token);

            Console.WriteLine("Download complete.");
        }
    }
}
