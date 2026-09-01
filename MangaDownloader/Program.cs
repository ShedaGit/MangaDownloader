using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using MangaDownloader.Core;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Sites;
using MangaDownloader.Tests;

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


                var options = ConfigurationLoader.Load(args);

                var archConv = new MangaArchiveConverter(options.ArchiveConverter);

                using var httpClient = new HttpClient();
                var downloadService = new MangaLibDownloadService(httpClient, options);

                var task = options.Pipeline switch
                {
                    Options.BasePipeline.Download => downloadService.DownloadAsync(token),
                    Options.BasePipeline.ArchiveConversion => archConv.ConvertAsync(token),
                    Options.BasePipeline.ImageConversion => throw new NotImplementedException(),
                    _ => throw new NotSupportedException($""),
                };


                Console.WriteLine("Starting service.");
                var start = DateTime.UtcNow;

                await task;

                var elapsed = DateTime.UtcNow - start;
                Console.WriteLine($"Work complete in {elapsed}.");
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
