using MangaDownloader.Core;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Sites
{
    public class MangaLibDownloadService
    {
        readonly MangaLibClient _Client;
        readonly ChapterDownloader _Downloader;
        readonly ImageConverter _Converter;
        readonly ChapterSelector _ChapterSelector;
        readonly TranslationSelector _TranslationSelector;
        readonly FilePacker _Packer;
        readonly OutputPathBuilder _OutputPathBuilder;
        readonly CbzWriter _Writer;
        readonly ConsoleProgress _ConsoleProgress;
        readonly DownloaderOptions _Options;

        public MangaLibDownloadService(HttpClient httpClient, DownloaderOptions options)
        {
            _Client = new(httpClient, options.Api);
            _Downloader = new(httpClient, options.Download);
            _Converter = new(options.Image);
            _ChapterSelector = new(options.Manga.Chapters);
            _TranslationSelector = new(options.Manga.Branches);
            _Packer = new();
            _OutputPathBuilder = new(options.Archive);
            _Writer = new(options.Archive);
            _ConsoleProgress = new();
            _Options = options;
        }

        public async Task DownloadAsync(CancellationToken token = default)
        {
            try
            {
                foreach (var url in _Options.Manga.Urls)
                    await DownloadMangaAsync(url, token);
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Cancellation requested.");
            }
        }

        public async Task DownloadMangaAsync(string url, CancellationToken token = default)
        {
            var title = await _Client.GetTitleAsync(url, token);

            Console.WriteLine($"Manga: {title}");

            var chapters = await _Client.GetChaptersV2Async(url, title, token);

            var selectedChapters = _ChapterSelector.Select(chapters);

            foreach (var chapter in selectedChapters)
                await DownloadChapterAsync(url, chapter, token);
        }

        async Task DownloadChapterAsync(string url, MangaLibChapter chapter, CancellationToken token)
        {
            var branches = _TranslationSelector.SelectBranches(chapter.Branches);

            foreach (var branch in branches)
            {
                var contentByBranch = await _Client.GetChapterV2Async(url, chapter, branch, token);
                
                var translators = string.IsNullOrWhiteSpace(contentByBranch.Translators)
                        ? "Unknown"
                        : $"{contentByBranch.Translators}";

                Console.WriteLine($"Chapter: {chapter.Name} {chapter.Volume}-{chapter.Number}");
                Console.WriteLine($"Translation: {translators ?? "Unknown"}");
                
                var files = await DownloadBranchAsync(url, contentByBranch, token);
                var convertedFiles = await ConvertImagesAsync(files, token);
                var packedFiles = PackFiles(convertedFiles);
                await ArchiveAsync(contentByBranch, packedFiles, token);
            }
        }

        async Task<IReadOnlyList<DownloadedPage>> DownloadBranchAsync(string url, MangaLibChapterContent content, CancellationToken token)
        {
            _ConsoleProgress.Reset();
            var progress = new Progress<DownloadProgress>(p =>
            {
                if (p.Error is not null)
                {
                    Console.WriteLine();
                    Console.WriteLine($"ERROR Page {p.Page}: {p.Error.Message}");
                    return;
                }

                _ConsoleProgress.Report("Downloading", p.Current, p.Total);
            });

            var files = await _Downloader.DownloadAsync(url, content.Pages, progress, token);
            return files;
        }

        async Task<IReadOnlyList<FormattedImage>> ConvertImagesAsync(IReadOnlyList<DownloadedPage> files, CancellationToken token)
        {
            _ConsoleProgress.Reset();
            var convertProgress = new Progress<ProgressInfo>(p =>
            {
                _ConsoleProgress.Report("Converting", p.Current, p.Total);
            });

            var convertedFiles = await _Converter.ConvertAsync(files, convertProgress, token);
            return convertedFiles;
        }

        IReadOnlyList<PackedFile> PackFiles(IReadOnlyList<FormattedImage> convertedFiles)
        {
            _ConsoleProgress.Reset();
            var packingProgress = new Progress<ProgressInfo>(p =>
            {
                _ConsoleProgress.Report("Packing", p.Current, p.Total);
            });

            var packedFiles = _Packer.Pack(convertedFiles, packingProgress);
            return packedFiles;
        }

        async Task ArchiveAsync(MangaLibChapterContent content, IReadOnlyList<PackedFile> packedFiles, CancellationToken token)
        {
            var outputPath = _OutputPathBuilder.BuildChapterPath(content);

            _ConsoleProgress.Reset();
            var cbzProgress = new Progress<ProgressInfo>(p =>
            {
                _ConsoleProgress.Report("Archiving", p.Current, p.Total);
            });

            await _Writer.WriteAsync(outputPath, packedFiles, cbzProgress, token);

            Console.WriteLine($"Saved as: {outputPath}");
            Console.WriteLine();
        }
    }
}
