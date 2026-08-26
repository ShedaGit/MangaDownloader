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

            try
            {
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

                Console.WriteLine("Starting download.");
                var start = DateTime.UtcNow;

                await downloadService.DownloadAsync(token);

                var elapsed = DateTime.UtcNow - start;
                Console.WriteLine($"Download complete in {elapsed}.");
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Cancellation requested.");
            }
            catch (InvalidOperationException ioe)
            {
                Console.WriteLine($"Invalid operation exception: {ioe.Message}.{Environment.NewLine} Stack:{Environment.NewLine}{ioe.StackTrace}");
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"{Environment.NewLine}{ex.Message}{Environment.NewLine} Stack:{Environment.NewLine}{ex.StackTrace}");
                if (ex.InnerException is not null)
                    Console.WriteLine($"{Environment.NewLine}{ex.InnerException.Message}{Environment.NewLine} InnerStack:{Environment.NewLine}{ex.InnerException.StackTrace}");
            }
            catch
            {
                Console.WriteLine("Unhandled exception occurred.");
                throw;
            }
        }
    }
}
