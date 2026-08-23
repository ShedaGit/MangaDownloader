using System.Text;
using MangaDownloader.Core;
using MangaDownloader.Models;
using MangaDownloader.Sites;

namespace MangaDownloader
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
            
            using var httpClient = new HttpClient();

            var client = new MangaLibClient(httpClient);

            const string url =
                //"https://mangalib.me/ru/manga/1283--fire-punch";
                "https://mangalib.me/ru/manga/7965--chainsaw-man";

            var title = await client.GetTitleAsync(url);

            Console.WriteLine(title);

            var chapters = await client.GetChaptersAsync(url);
            var chapters2 = await client.GetChaptersV2Async(url);

            var firstChapter = chapters[0];
            var content = await client.GetChapterAsync(
                url,
                firstChapter);

            var firstChapter2 = chapters2[0];
            var content2 = await client.GetChapterV2Async(
                url,
                firstChapter,
                firstChapter2.Branches[1]);

            Console.WriteLine($"{firstChapter.Title} {firstChapter.Volume}-{firstChapter.Number}");

            var downloader = new ChapterDownloader(
                httpClient,
                maxConcurrency: 4,
                retries: 3);

            var consoleProgress = new ConsoleProgress();

            var progress = new Progress<DownloadProgress>(p =>
            {
                if (p.Error is not null)
                {
                    Console.WriteLine();
                    Console.WriteLine(
                        $"ERROR Page {p.Page}: {p.Error.Message}");
                    return;
                }

                consoleProgress.Report(
                    "Downloading",
                    p.Current,
                    p.Total);
            });

            var files = await downloader.DownloadAsync(
                url,
                content.Pages,
                progress);

            var filePacker = new FilePacker();

            consoleProgress.Reset();
            var convertProgress = new Progress<ProgressInfo>(p =>
            {
                consoleProgress.Report("Converting", p.Current, p.Total);
            });

            var converter = new ImageConverter(maxConcurrency: 4);

            var convertedFiles = await converter.ConvertAsync(files, convertProgress);

            consoleProgress.Reset();
            var packingProgress = new Progress<ProgressInfo>(p =>
            {
                consoleProgress.Report("Packing", p.Current, p.Total);
            });

            var packedFiles = filePacker.Pack(convertedFiles, packingProgress);

            var translators = content.Translators is null
                ? string.Empty
                : $" ({content.Translators})";

            var outputPath =
                $"{content.Title} - {content.Number:0.###}{translators}.cbz";

            outputPath = Path.Combine(@"C:\Users\Daniel\Downloads\test", outputPath);

            consoleProgress.Reset();
            var cbzProgress = new Progress<ProgressInfo>(p =>
            {
                consoleProgress.Report("Archiving", p.Current, p.Total);
            });

            var writer = new CbzWriter();
            await writer.WriteAsync(
                outputPath,
                packedFiles,
                cbzProgress);
        }
    }
}
