using System.Globalization;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;
using MangaDownloader.Sites;

namespace MangaDownloader.Core;

public class MangaStateWriter
{
    readonly MangaLibClient _Client;
    readonly DownloaderOptions _Options;
    readonly DownloadStateWriter _StateWriter;

    public MangaStateWriter(HttpClient httpClient, DownloadStateWriter stateWriter, DownloaderOptions options)
    {
        _Client = new(httpClient, options.Api);
        _StateWriter = stateWriter;
        _Options = options;
        _StateWriter = stateWriter;
    }

    public async Task UpdateStateAsync(CancellationToken token = default)
    {
        try
        {
            foreach (var url in _Options.Manga.Urls)
            {
                try
                {
                    await UpdateMangaAsync(url, token);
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

            _StateWriter.Save();
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Cancellation requested.");
        }
    }

    public async Task UpdateMangaAsync(string url, CancellationToken token = default)
    {
        var title = await BackOffPolling.PollAsync(
                () => _Client.GetTitleAsync(url, token),
                status => status is not null,
                maxAttempts: _Options.Download.RequestRetries,
                initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                token);

        Console.WriteLine($"Manga: {title}");

        var meta = await BackOffPolling.PollAsync(
                () => _Client.GetMetaAsync(url, token),
                status => status is not null,
                maxAttempts: _Options.Download.RequestRetries,
                initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                token);

        var chapters = await BackOffPolling.PollAsync(
                () => _Client.GetChaptersV2Async(url, title, token),
                status => status is not null,
                maxAttempts: _Options.Download.RequestRetries,
                initialDelay: TimeSpan.FromSeconds(_Options.Download.RequestInitialTimeoutSeconds),
                maxDelay: TimeSpan.FromSeconds(_Options.Download.RequestMaxTimeoutSeconds),
                token);

        SetMangaStatus(title, chapters, meta);

        var jitter = Random.Shared.NextDouble() * 0.4 - 0.2;
        await Task.Delay(TimeSpan.FromMilliseconds(_Options.Download.DelayMilliseconds * (1 + jitter)), token);
    }

    private void SetMangaStatus(string title, IReadOnlyList<MangaLibChapter> chapters, MangaLibMeta status)
    {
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

        _StateWriter.SetMeta(title, status);

        _StateWriter.ScanDownloadedFiles(title);
    }
}
