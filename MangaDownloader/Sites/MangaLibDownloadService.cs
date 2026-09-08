using MangaDownloader.Core;
using MangaDownloader.Extensions;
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
        readonly CbzWriter _Writer;
        readonly ConsoleProgress _ConsoleProgress;
        readonly DownloaderOptions _Options;

        public MangaLibDownloadService(HttpClient httpClient, DownloaderOptions options)
        {
            _Client = new(httpClient, options.Api);
            _Downloader = new(httpClient, options.Download, options.Api);
            _Converter = new(options.Image);
            _ChapterSelector = new(options.Manga.Chapters);
            _TranslationSelector = new(options.Manga.Branches);
            _Packer = new();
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
            var title = await BackOffPolling.PollAsync(
                    () => _Client.GetTitleAsync(url, token),
                    status => status is not null,
                    maxAttempts: 10,
                    initialDelay: TimeSpan.FromSeconds(1),
                    maxDelay: TimeSpan.FromSeconds(10),
                    token);

            Console.WriteLine($"Manga: {title}");

            var chapters = await BackOffPolling.PollAsync(
                    () => _Client.GetChaptersV2Async(url, title, token),
                    status => status is not null,
                    maxAttempts: 10,
                    initialDelay: TimeSpan.FromSeconds(1),
                    maxDelay: TimeSpan.FromSeconds(10),
                    token);

            var selectedChapters = _ChapterSelector.Select(chapters);

            foreach (var chapter in selectedChapters)
                await DownloadChapterAsync(url, chapter, token);
        }

        async Task DownloadChapterAsync(string url, MangaLibChapter chapter, CancellationToken token)
        {
            var branches = _TranslationSelector.SelectBranches(chapter.Branches);

            foreach (var branch in branches)
            {
                var contentByBranch = await BackOffPolling.PollAsync(
                        () => _Client.GetChapterV2Async(url, chapter, branch, token),
                        status => status is not null,
                        maxAttempts: 10,
                        initialDelay: TimeSpan.FromSeconds(1),
                        maxDelay: TimeSpan.FromSeconds(10),
                        token);

                var translators = string.IsNullOrWhiteSpace(contentByBranch.Translators)
                        ? "Unknown"
                        : $"{contentByBranch.Translators}";

                Console.WriteLine($"Chapter: {chapter.Name} {chapter.Volume}-{chapter.Number}");
                Console.WriteLine($"Translation: {translators ?? "Unknown"}");
                
                var files = await BackOffPolling.PollAsync(
                        () => DownloadBranchAsync(url, contentByBranch, token),
                        status => status is not null,
                        maxAttempts: 10,
                        initialDelay: TimeSpan.FromSeconds(1),
                        maxDelay: TimeSpan.FromSeconds(10),
                        token);

                var convertedFiles = await ConvertImagesAsync(files, token);
                var chapterPack = PackFiles(convertedFiles);
                await ArchiveAsync(contentByBranch, chapterPack, token);

                await Task.Delay(TimeSpan.FromMilliseconds(_Options.Download.RequestDelayMilliseconds), token);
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

        ChapterPack PackFiles(IReadOnlyList<FormattedImage> convertedFiles)
        {
            _ConsoleProgress.Reset();
            var packingProgress = new Progress<ProgressInfo>(p =>
            {
                _ConsoleProgress.Report("Packing", p.Current, p.Total);
            });

            var chapterPack = _Packer.Pack(convertedFiles, packingProgress);
            return chapterPack;
        }

        async Task ArchiveAsync(MangaLibChapterContent content, ChapterPack chapterPack, CancellationToken token)
        {
            _ConsoleProgress.Reset();
            var cbzProgress = new Progress<ProgressInfo>(p =>
            {
                _ConsoleProgress.Report("Archiving", p.Current, p.Total);
            });

            await _Writer.WriteAsync(content, chapterPack, cbzProgress, token);
        }
    }
}
