using MangaDownloader.Core;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Sites;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MangaDownloader
{
    internal class Program
    {
        static readonly JsonSerializerOptions _JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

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


                if (File.Exists(options.StateFilePath))
                {
                    var cont = File.ReadAllText(options.StateFilePath);
                    options.State = JsonSerializer.Deserialize<DownloadState>(cont, _JsonOptions).NotNull();
                }
                else
                {
                    using (var stream = File.Create(options.StateFilePath)) { };
                    options.State = new();
                    File.WriteAllText(options.StateFilePath, "{}");
                }

                using var httpClient = new HttpClient()
                {
                    Timeout = TimeSpan.FromSeconds(300)
                };

                if (false == Directory.Exists("logs"))
                    Directory.CreateDirectory("logs");


                using var stateWriter = new DownloadStateWriter(options.StateFilePath, options.Archive.OutputDirectory);

                var downloadService = new MangaLibDownloadService(httpClient, stateWriter, options);
                var zazazaService = new ZazazaDownloader(httpClient, options.Api);
                var stateService = new MangaStateWriter(httpClient, stateWriter, options);

                var task = options.Pipeline switch
                {
                    //Options.BasePipeline.Download => downloadService.DownloadAsync(token),
                    Options.BasePipeline.Download => downloadService.DownloadByEndpoint(token),
                    //Options.BasePipeline.DownloadZazaza => zazazaService.DownloadMangaAsync(book, outputDirectory: "output", maxWorkers: 8, cancellationToken: token),
                    Options.BasePipeline.DownloadMissing => downloadService.DownloadMissing(token),
                    Options.BasePipeline.ArchiveConversion => archConv.ConvertAsync(token),
                    Options.BasePipeline.ImageConversion => throw new NotImplementedException(),
                    Options.BasePipeline.UpdateState => stateService.UpdateStateAsync(token),
                    Options.BasePipeline.UpdateStateByUrl => stateService.UpdateStateByUrlAsync(token),
                    _ => throw new NotSupportedException($"{options.Pipeline} is not supported"),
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
