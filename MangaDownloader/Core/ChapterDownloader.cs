using System.Diagnostics.CodeAnalysis;
using System.Net;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Core
{
    public sealed class ChapterDownloader
    {
        readonly HttpClient _HttpClient;
        readonly DownloadOptions _Options;
        readonly ApiOptions _ApiOptions;
        readonly object _lock = new();
        readonly static HashSet<HttpStatusCode> _Fallback = [
                HttpStatusCode.NotFound,
                HttpStatusCode.BadRequest,
                HttpStatusCode.InternalServerError,
                HttpStatusCode.GatewayTimeout
            ];
        public ChapterDownloader(HttpClient httpClient, DownloadOptions download, ApiOptions apiOptions)
        {
            _HttpClient = httpClient;
            _Options = download;
            _ApiOptions = apiOptions;
        }

        public async Task<IReadOnlyList<DownloadedPage>> DownloadAsync(
            DownloadMeta meta,
            IReadOnlyList<MangaLibPage> pages,
            IProgress<DownloadProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var result = new DownloadedPage[pages.Count];
            var completed = 0;

            if (false == TryMapSpecialValue(meta.SpecialValue, out var endpoint))
                endpoint = _ApiOptions.BaseEndpoint;

            var limiter = new RequestRateLimiter(_Options.PageRateLimit);
            
            using var semaphore = new SemaphoreSlim(_Options.MaxConcurrency);

            var tasks = pages.Select(async (page, index) =>
            {
                await semaphore.WaitAsync(cancellationToken);

                try
                {
                    if (_Options.PageRateLimit > 0)
                        await limiter.WaitBeforeRequestAsync(cancellationToken);

                    var data = await BackOffPolling.PollAsync(() => DownloadPageAsync(page.Url, endpoint, cancellationToken),
                        status => status is not null,
                        maxAttempts: _Options.RequestRetries,
                        initialDelay: TimeSpan.FromSeconds(1),
                        maxDelay: TimeSpan.FromSeconds(600),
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

        async Task<byte[]> DownloadPageAsync(
            string url,
            Endpoint endpoint,
            CancellationToken cancellationToken)
        {
            Exception? lastException = null;

            for (var attempt = 0; attempt <= _Options.PageDownloadRetries; attempt++)
            {
                HttpStatusCode? status = null;
                try
                {
                    using var request = new HttpRequestMessage(
                        HttpMethod.Get,
                        url);

                    request.Headers.Referrer = new Uri(endpoint.Referer);

                    using var response = await _HttpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken);

                    status = response.StatusCode;

                    response.EnsureSuccessStatusCode();

                    return await response.Content.ReadAsByteArrayAsync(
                        cancellationToken);
                }
                catch (Exception ex) when (
                    ex is HttpRequestException ||
                    ex is IOException)
                {
                    bool hasInternet = false;
                    try
                    {
                        using var ping = new System.Net.NetworkInformation.Ping();

                        var reply = await ping.SendPingAsync("8.8.8.8", 3000);

                        hasInternet = reply.Status == System.Net.NetworkInformation.IPStatus.Success;
                    }
                    catch
                    {
                        Console.WriteLine("No internet access.");
                    }

                    if (hasInternet && endpoint.ImageFallbackServer is not null && url.Contains(endpoint.ImageFallbackServer) && status == HttpStatusCode.NotFound)
                    {
                        return await Task.FromResult<byte[]>([]);
                    }

                    if (hasInternet && status is not null && attempt > 2 && _Fallback.Contains(status.NotNull()))
                    {
                        var fallbackServer = url.Replace(endpoint.ImageServer, endpoint.ImageFallbackServer);

                        var content = $"\"{url}\" to \"{fallbackServer}\"{Environment.NewLine}";
                        lock (_lock)
                        {
                            Console.WriteLine(content);
                            File.AppendAllText("logs\\substitutions.txt", content);
                        } 

                        url = fallbackServer;
                    }

                    lastException = ex;

                    if (attempt >= _Options.PageDownloadRetries)
                        break;

                    await Task.Delay(TimeSpan.FromSeconds((attempt + 2) * 2),
                        cancellationToken);
                }
            }

            throw new HttpRequestException(
                $"Failed to download page: {url}",
                lastException);
        }

        bool TryMapSpecialValue(string? specialValue, [NotNullWhen(true)] out Endpoint? endpoint)
        {
            endpoint = null;

            var value = specialValue.NullIfEmptyOfWhiteSpace();

            if (value is null || false == _ApiOptions.ExtraEndpoints.TryGetValue(value, out endpoint))
                return false;

            return true;
        }
    }

    public class RequestRateLimiter
    {
        readonly int _RequestsPerBatch;
        static readonly TimeSpan _BatchDelay = TimeSpan.FromSeconds(1.5);

        int _RequestCount;
        readonly SemaphoreSlim _BatchLock = new(1, 1);

        public RequestRateLimiter(int limit)
        {
            _RequestsPerBatch = limit;
        }

        internal async Task WaitBeforeRequestAsync(CancellationToken cancellationToken)
        {
            await _BatchLock.WaitAsync(cancellationToken);

            try
            {
                if (_RequestCount >= _RequestsPerBatch)
                {
                    _RequestCount = 0;

                    var jitter = Random.Shared.NextDouble() * 0.4 - 0.2;

                    await Task.Delay(_BatchDelay * (1 + jitter), cancellationToken);
                }

                _RequestCount++;
            }
            finally
            {
                _BatchLock.Release();
            }
        }
    }
}