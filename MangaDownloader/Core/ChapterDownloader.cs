using MangaDownloader.Models;

namespace MangaDownloader.Core
{
    public sealed class ChapterDownloader
    {
        private readonly HttpClient _httpClient;
        private readonly int _maxConcurrency;
        private readonly int _retries;

        public ChapterDownloader(
            HttpClient httpClient,
            int maxConcurrency = 4,
            int retries = 3)
        {
            _httpClient = httpClient;
            _maxConcurrency = maxConcurrency;
            _retries = retries;
        }

        public async Task<IReadOnlyList<DownloadedPage>> DownloadAsync(
            string referer,
            IReadOnlyList<MangaLibPage> pages,
            IProgress<DownloadProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var result = new DownloadedPage[pages.Count];
            var completed = 0;

            using var semaphore = new SemaphoreSlim(_maxConcurrency);

            var tasks = pages.Select(async (page, index) =>
            {
                await semaphore.WaitAsync(cancellationToken);

                try
                {
                    var data = await DownloadPageAsync(
                        page.Url,
                        referer,
                        cancellationToken);

                    result[index] = new DownloadedPage
                    {
                        Page = page.Number,
                        Data = data,
                    };

                    var current = Interlocked.Increment(ref completed);

                    progress?.Report(new DownloadProgress(
                        page.Number,
                        current,
                        pages.Count,
                        null));
                }
                catch (Exception ex)
                {
                    progress?.Report(new DownloadProgress(
                        page.Number,
                        completed,
                        pages.Count,
                        ex));

                    throw;
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);

            return result;
        }

        private async Task<byte[]> DownloadPageAsync(
            string url,
            string referer,
            CancellationToken cancellationToken)
        {
            Exception? lastException = null;

            for (var attempt = 0; attempt <= _retries; attempt++)
            {
                try
                {
                    using var request = new HttpRequestMessage(
                        HttpMethod.Get,
                        url);

                    request.Headers.Referrer = new Uri(referer);

                    using var response = await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken);

                    response.EnsureSuccessStatusCode();

                    return await response.Content.ReadAsByteArrayAsync(
                        cancellationToken);
                }
                catch (Exception ex) when (
                    ex is HttpRequestException ||
                    ex is IOException)
                {
                    lastException = ex;

                    if (attempt >= _retries)
                        break;

                    await Task.Delay(
                        TimeSpan.FromSeconds(attempt + 1),
                        cancellationToken);
                }
            }

            throw new InvalidOperationException(
                $"Failed to download page: {url}",
                lastException);
        }
    }
}