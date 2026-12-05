using System.Globalization;
using System.Text;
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
        readonly OutputPathBuilder _OutputPathBuilder;
        readonly ConsoleProgress _ConsoleProgress;
        readonly DownloaderOptions _Options;
        readonly DownloadStateWriter _StateWriter;

        public MangaLibDownloadService(HttpClient httpClient, DownloadStateWriter stateWriter, DownloaderOptions options)
        {
            _Client = new(httpClient, options.Api);
            _Downloader = new(httpClient, options.Download, options.Api);
            _Converter = new(options.Image);
            _ChapterSelector = new(options.Manga.Chapters);
            _TranslationSelector = new(options.Manga.Branches);
            _Packer = new();
            _Writer = new(options.Archive);
            _OutputPathBuilder = new(options.Archive);
            _ConsoleProgress = new();
            _Options = options;
            _StateWriter = stateWriter;
        }

        [Obsolete($"Use {nameof(DownloadByEndpoint)} instead.")]
        public async Task DownloadAsync(CancellationToken token = default)
        {
            try
            {
                foreach (var url in _Options.Manga.Urls)
                {
                    try
                    {
                        await DownloadMangaAsync(url, token);
                        _StateWriter.Save();
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"{ex.Message}{Environment.NewLine}Stack:{ex.StackTrace}");
                        File.AppendAllText("logs\\errors.txt", $"\"{url}\"{Environment.NewLine}");
                        File.AppendAllText("logs\\exceptions.txt", $"{url}{Environment.NewLine}{ex.Message}{Environment.NewLine}Stack:{ex.StackTrace}{Environment.NewLine}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Cancellation requested.");
            }
        }

        public async Task DownloadMissing(CancellationToken token = default)
        {
            var states = _StateWriter.GetMangaStates();

            foreach (var downloadedManga in states)
            {
                try
                {
                    var downloadMeta = new DownloadMeta(downloadedManga.Title, downloadedManga.Slug, downloadedManga.SpecialValue);

                    var meta = await EnsureTitle(downloadMeta, token);

                    await DownloadMangaAsync(meta, token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"{ex.Message}{Environment.NewLine}Stack:{ex.StackTrace}");
                    File.AppendAllText("logs\\errors.txt", $"\"{downloadedManga.Slug}\"{Environment.NewLine}");
                    File.AppendAllText("logs\\exceptions.txt", $"{downloadedManga.Slug}{Environment.NewLine}{ex.Message}{Environment.NewLine}Stack:{ex.StackTrace}{Environment.NewLine}");
                }
            }
        }

        public async Task DownloadByEndpoint(CancellationToken token = default)
        {
            foreach (var url in _Options.Manga.Urls)
            {
                try
                {
                    var temp = ParseUrlToMeta(url, string.Empty);

                    var meta = await EnsureTitle(temp, token);

                    await DownloadMangaAsync(meta, token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"{ex.Message}{Environment.NewLine}Stack:{ex.StackTrace}");
                    File.AppendAllText("logs\\errors.txt", $"\"{url}\"{Environment.NewLine}");
                    File.AppendAllText("logs\\exceptions.txt", $"{url}{Environment.NewLine}{ex.Message}{Environment.NewLine}Stack:{ex.StackTrace}{Environment.NewLine}");
                }
            }
        }

        async Task<DownloadMeta> EnsureTitle(DownloadMeta meta, CancellationToken token)
        {
            var title = await BackOffPolling.PollAsync(
                () => _Client.GetTitleAsync(meta, token),
                status => status is not null,
                maxAttempts: _Options.Download.RequestRetries,
                initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                token);
            
            return meta.Title.Equals(title, StringComparison.Ordinal) 
                ? meta 
                : new DownloadMeta(title, meta.Slug, meta.SpecialValue);
        }

        async Task DownloadMangaAsync(DownloadMeta downloadMeta, CancellationToken token)
        {
            Console.WriteLine($"Manga: {downloadMeta.Title}");
            await DelayWithJitter(token);

            var meta = await BackOffPolling.PollAsync(
                    () => _Client.GetMetaAsync(downloadMeta, token),
                    status => status is not null,
                    maxAttempts: _Options.Download.RequestRetries,
                    initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                    maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                    token);
            await DelayWithJitter(token);

            var chapters = await BackOffPolling.PollAsync(
                () => _Client.GetChaptersByEndpointAsync(downloadMeta, token),
                status => status is not null,
                maxAttempts: _Options.Download.RequestRetries,
                initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                token);
            await DelayWithJitter(token);

            _StateWriter.SetSourceChapters(
                downloadMeta.Title,
                chapters
                    .SelectMany(chapter => chapter.Branches.Select(branch =>
                        new SourceChapter
                        {
                            Volume = double.Parse(
                                chapter.Volume,
                                CultureInfo.InvariantCulture),

                            Number = chapter.Number,
                            NumberRaw = chapter.NumberRaw,
                            BranchId = TranslationSelector.GetTranslators(branch),

                            IsOpen = true
                        })));

            _StateWriter.SetMeta(downloadMeta.Title, meta);

            if (false == downloadMeta.SpecialValue.IsNullOrWhiteSpace())
                _StateWriter.SetSpecialValue(downloadMeta.Title, downloadMeta.SpecialValue);

            _StateWriter.ScanDownloadedFiles(downloadMeta.Title);

            try
            {
                await DownloadMissingChapters(downloadMeta, chapters, token);
            }
            finally
            {
                _StateWriter.ScanDownloadedFiles(downloadMeta.Title);
            }

            _StateWriter.Save();
        }

        async Task DownloadMissingChapters(DownloadMeta downloadMeta, IReadOnlyList<MangaLibChapter> chapters, CancellationToken token)
        {
            var referer = _Client.GetReferer(downloadMeta.SpecialValue);

            bool isChapterOpen = true;
            foreach (var chapter in chapters)
            {
                if (isChapterOpen == false)
                    break;
                var branches = _TranslationSelector.SelectBranches(chapter.Branches);

                foreach (var branch in branches)
                {
                    if (IsBranchDownloaded(chapter, branch))
                    {
                        Console.WriteLine($"Chapter {chapter.Volume}-{chapter.NumberRaw} {chapter.Name} already exists, skipping.");
                        continue;
                    }

                    var contentByBranch = await BackOffPolling.PollAsync(
                            () => _Client.GetChapterV2Async(downloadMeta, chapter, branch, token),
                            status => status is not null,
                            maxAttempts: _Options.Download.RequestRetries,
                            initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                            maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                            token);
                    await DelayWithJitter(token);

                    if (contentByBranch.Pages.Count == 0 || contentByBranch.IsOpen == false)
                    {
                        isChapterOpen = contentByBranch.IsOpen ?? true;
                        Console.WriteLine($"There is no pages for {chapter.Name} {chapter.Volume}-{chapter.Number}, is chapter open '{contentByBranch.IsOpen}'");
                        await DelayWithJitter(token);
                        continue;
                    }

                    var translators = string.IsNullOrWhiteSpace(contentByBranch.Translators)
                            ? "Unknown"
                            : $"{contentByBranch.Translators}";

                    Console.WriteLine($"Chapter: {chapter.Name} {chapter.Volume}-{chapter.Number}");
                    Console.WriteLine($"Translation: {translators ?? "Unknown"}");

                    var files = await BackOffPolling.PollAsync(
                            () => DownloadBranchAsync(downloadMeta, contentByBranch, token),
                            status => status is not null,
                            maxAttempts: _Options.Download.RequestRetries,
                            initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                            maxDelay: TimeSpan.FromSeconds(20),
                            token);

                    var convertedFiles = await ConvertImagesAsync(files, token);

                    if (convertedFiles.Any(i => i.SourceFormat == ImageFormat.Unknown))
                    {
                        var content = $"Chapter {chapter.Volume}-{chapter.Number} in manga '{chapter.Title}' contains corrupted images.{Environment.NewLine}";
                        Console.WriteLine(content);
                        File.AppendAllText("logs\\corrupted.txt", content);
                    }

                    var chapterPack = PackFiles(convertedFiles);
                    await ArchiveAsync(contentByBranch, chapterPack, token);

                    await DelayWithJitter(token);
                }
            }
        }

        public async Task DownloadMangaAsync(string url, CancellationToken token = default)
        {
            var title = await BackOffPolling.PollAsync(
                    () => _Client.GetTitleAsync(url, token),
                    status => status is not null,
                    maxAttempts: _Options.Download.RequestRetries,
                    initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                    maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                    token);

            Console.WriteLine($"Manga: {title}");
            await DelayWithJitter(token);

            var meta = await BackOffPolling.PollAsync(
                    () => _Client.GetMetaAsync(url, token),
                    status => status is not null,
                    maxAttempts: _Options.Download.RequestRetries,
                    initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                    maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                    token);
            await DelayWithJitter(token);

            var chapters = await BackOffPolling.PollAsync(
                    () => _Client.GetChaptersV2Async(url, title, token),
                    status => status is not null,
                    maxAttempts: _Options.Download.RequestRetries,
                    initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                    maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                    token);
            await DelayWithJitter(token);

            _StateWriter.SetSourceChapters(
                title,
                chapters
                    .SelectMany(chapter => chapter.Branches.Select(branch =>
                        new SourceChapter
                        {
                            Volume = double.Parse(
                                chapter.Volume,
                                CultureInfo.InvariantCulture),

                            Number = chapter.Number,
                            NumberRaw = chapter.NumberRaw,
                            BranchId = TranslationSelector.GetTranslators(branch),

                            IsOpen = true
                        })));

            _StateWriter.SetMeta(title, meta);

            _StateWriter.ScanDownloadedFiles(title);

            var selectedChapters = _ChapterSelector.Select(chapters);

            try
            {
                foreach (var chapter in selectedChapters)
                    await DownloadChapterAsync(url, chapter, token);
            }
            finally
            {
                _StateWriter.ScanDownloadedFiles(title);
            }
        }

        async Task DownloadChapterAsync(string url, MangaLibChapter chapter, CancellationToken token)
        {
            var branches = _TranslationSelector.SelectBranches(chapter.Branches);

            foreach (var branch in branches)
            {
                if (IsBranchDownloaded(chapter, branch))
                {
                    Console.WriteLine($"Chapter {chapter.Volume}-{chapter.Number} {chapter.Name} already exists, skipping.");
                    continue;
                }

                var contentByBranch = await BackOffPolling.PollAsync(
                        () => _Client.GetChapterV2Async(url, chapter, branch, token),
                        status => status is not null,
                        maxAttempts: _Options.Download.RequestRetries,
                        initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                        maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                        token);
                await DelayWithJitter(token);

                if (contentByBranch.Pages.Count == 0 || contentByBranch.IsOpen == false)
                {
                    Console.WriteLine($"There is no pages for {chapter.Name} {chapter.Volume}-{chapter.Number}({chapter.NumberRaw}), is chapter open '{contentByBranch.IsOpen}'");
                    await DelayWithJitter(token);
                    continue;
                }

                var translators = string.IsNullOrWhiteSpace(contentByBranch.Translators)
                        ? "Unknown"
                        : $"{contentByBranch.Translators}";

                Console.WriteLine($"Chapter: {chapter.Name} {chapter.Volume}-{chapter.Number}({chapter.NumberRaw})");
                Console.WriteLine($"Translation: {translators ?? "Unknown"}");

                var meta = new DownloadMeta(chapter.Title, chapter.Title.GetSeriesSlug(), SpecialValue: null);

                var files = await BackOffPolling.PollAsync(
                        () => DownloadBranchAsync(meta, contentByBranch, token),
                        status => status is not null,
                        maxAttempts: _Options.Download.RequestRetries,
                        initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                        maxDelay: TimeSpan.FromSeconds(20),
                        token);

                var convertedFiles = await ConvertImagesAsync(files, token);

                if (convertedFiles.Any(i => i.SourceFormat == ImageFormat.Unknown))
                {
                    var content = $"Chapter {chapter.Volume}-{chapter.Number} in manga '{chapter.Title}' contains corrupted images.{Environment.NewLine}";
                    Console.WriteLine(content);
                    File.AppendAllText("logs\\corrupted.txt", content);
                }

                var chapterPack = PackFiles(convertedFiles);
                await ArchiveAsync(contentByBranch, chapterPack, token);

                await DelayWithJitter(token);
            }
        }

        async Task<IReadOnlyList<DownloadedPage>> DownloadBranchAsync(DownloadMeta meta, MangaLibChapterContent content, CancellationToken token)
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

            var files = await _Downloader.DownloadAsync(meta, content.Pages, progress, token);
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

        async Task DelayWithJitter(CancellationToken token)
        {
            if (_Options.Download.EnableJitterDelay)
            {
                var jitter = Random.Shared.NextDouble() * 0.4 - 0.2;
                await Task.Delay(TimeSpan.FromMilliseconds(_Options.Download.DelayMilliseconds * (1 + jitter)), token);
            }
        }

        bool IsBranchDownloaded(MangaLibChapter chapter, MangaBranch branch)
        {
            if (IsDownloadedInState(chapter, branch))
                return true;

            var path = _OutputPathBuilder.BuildChapterPath(new()
            {
                Title = chapter.Title,
                Name = chapter.Name,
                Translators = TranslationSelector.GetTranslators(branch),
                Volume = chapter.Volume,
                Number = chapter.Number,
                NumberRaw = chapter.NumberRaw,
                Language = "ru",
                Pages = [],
                IsOpen = null,
            });

            return File.Exists(path);
        }

        bool IsDownloadedInState(MangaLibChapter chapter, MangaBranch branch)
        {
            var guid = CreateStableGuid(chapter.Title);

            return double.TryParse(chapter.Volume, out var volume)
                            && _Options.State.Mangas.TryGetValue(guid, out var manga)
                            && manga.DownloadedChapters.Any(ch =>
                                ch.Volume == volume
                                && NumbersEqual(ch, chapter)
                                && ch.BranchId == TranslationSelector.GetTranslators(branch));
        }

        bool NumbersEqual(DownloadedChapter x, MangaLibChapter y)
            => x.NumberRaw is not null
                ? x.NumberRaw.Equals(y.NumberRaw, StringComparison.Ordinal) && x.Number == y.Number
                : x.Number == y.Number;

        Guid CreateStableGuid(string mangaName)
        {
            var normalized = mangaName
                .Trim()
                .ToUpperInvariant();

            var hash = System.Security.Cryptography.SHA256.HashData(
                Encoding.UTF8.GetBytes(normalized));

            Span<byte> bytes = stackalloc byte[16];
            hash.AsSpan(0, 16).CopyTo(bytes);

            return new Guid(bytes);
        }

        DownloadMeta ParseUrlToMeta(string url, string title)
        {
            var uri = new Uri(url);

            var specialValue = uri.Host switch
            {
                "hentailib.me" => "hentailib",
                "v2.shlib.life" => "slashlib",
                "mangalib.me" => null,
                _ => throw new NotSupportedException($"{uri.Host} is not supported for special values")
            };

            var downloadMeta = new DownloadMeta(title, url.GetSeriesSlug(), specialValue);

            return downloadMeta;
        }
    }
}
