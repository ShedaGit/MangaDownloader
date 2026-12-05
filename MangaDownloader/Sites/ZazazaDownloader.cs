using System;
using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Threading;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Sites
{
    public sealed class ZazazaDownloader
    {
        private const int DefaultDownloadWorkers = 8;
        private const int MaxDownloadWorkers = 16;

        private static readonly HashSet<string> AllowedExtensions =
        [
            ".jpg",
            ".jpeg",
            ".png",
            ".webp",
            ".wepb"
        ];

        private static readonly Dictionary<string, string> ContentTypeToExtension =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["image/jpeg"] = ".jpg",
                ["image/jpg"] = ".jpg",
                ["image/png"] = ".png",
                ["image/webp"] = ".webp"
            };

        readonly HttpClient _httpClient;
        readonly ApiOptions _ApiOptions;

        public ZazazaDownloader(HttpClient httpClient, ApiOptions apiOptions)
        {
            _httpClient = httpClient;
            _ApiOptions = apiOptions;
        }

        public async Task DownloadMangaAsync(
            Book book,
            string outputDirectory = "manga",
            int maxWorkers = DefaultDownloadWorkers,
            CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(outputDirectory);

            foreach (var volume in book.Volumes.OrderBy(v => v.VolumeNumber))
            {
                foreach (var chapter in volume.Chapters.OrderBy(c => c.Number))
                {
                    var name = $"{volume.VolumeNumber}-{chapter.Number}";

                    if (chapter.Title.NullIfEmptyOfWhiteSpace() is not null)
                        name += $" - {chapter.Title}";

                    Console.WriteLine($"Downloading: {name}");
                    await DownloadChapterAsync(chapter.Url, outputDirectory, name, maxWorkers, cancellationToken);
                }
            }
        }

        async Task<DownloadResult> DownloadChapterAsync(
            string url,
            string outputDirectory = "manga",
            string? cbzFileName = null,
            int maxWorkers = DefaultDownloadWorkers,
            CancellationToken cancellationToken = default)
        {
            maxWorkers = Math.Clamp(
                maxWorkers,
                1,
                MaxDownloadWorkers);

            var zazaza = _ApiOptions.ExtraEndpoints["Zazaza"];

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Referrer = new Uri(zazaza.Referer);
            req.Headers.TryAddWithoutValidation("Cookie", zazaza.Token);
            req.Headers.TryAddWithoutValidation("Sec-Ch-Ua", "\"Chromium\";v=\"152\", \"Not?A_Brand\";v=\"24\", \"Google Chrome\";v=\"152\"");

            var responseMessage = await _httpClient.SendAsync(
                req,
                cancellationToken);

            var html = await responseMessage.Content.ReadAsStringAsync(cancellationToken);

            var images = ExtractImageUrls(html);

            if (images.Count == 0)
                throw new InvalidOperationException(
                    "Не удалось извлечь ссылки на изображения.");

            var pages = new PageDownloadResult[images.Count];

            using var semaphore = new SemaphoreSlim(
                Math.Min(maxWorkers, images.Count));

            var tasks = images
                .Select((image, index) =>
                    DownloadPageAsync(
                        index + 1,
                        image.BaseUrl,
                        image.Path,
                        pages,
                        semaphore,
                        images.Count,
                        cancellationToken))
                .ToArray();

            await Task.WhenAll(tasks);

            var failed = pages
                .Where(x => x.Error is not null)
                .Select(x => x.Error!)
                .ToList();

            var successfulPages = pages
                .Where(x => x.Data is not null)
                .OrderBy(x => x.Index)
                .ToList();

            if (successfulPages.Count == 0)
            {
                return new DownloadResult
                {
                    Total = images.Count,
                    Saved = 0,
                    Failed = failed,
                    CbzPath = null
                };
            }

            cbzFileName = NormalizeCbzFileName(cbzFileName);

            var cbzPath = Path.Combine(
                outputDirectory,
                cbzFileName);

            await CreateCbzAsync(
                successfulPages,
                cbzPath,
                cancellationToken);

            return new DownloadResult
            {
                Total = images.Count,
                Saved = successfulPages.Count,
                Failed = failed,
                CbzPath = cbzPath
            };
        }

        private async Task DownloadPageAsync(
            int index,
            string baseUrl,
            string path,
            PageDownloadResult[] results,
            SemaphoreSlim semaphore,
            int total,
            CancellationToken cancellationToken)
        {
            await semaphore.WaitAsync(cancellationToken);

            try
            {
                var imageUrl = BuildImageUrl(baseUrl, path);

                if (imageUrl.Contains(".rmr.rocks/auto"))
                {
                }
                else
                {
                    imageUrl = imageUrl.Split('?')[0];
                }

                try
                {
                    var zazaza = _ApiOptions.ExtraEndpoints["Zazaza"];

                    using var req = new HttpRequestMessage(HttpMethod.Get, imageUrl);
                    req.Headers.Referrer = new Uri(zazaza.ServerUrl);
                    req.Headers.TryAddWithoutValidation("Cookie", zazaza.Token);
                    req.Headers.TryAddWithoutValidation("Sec-Ch-Ua", "\"Chromium\";v=\"152\", \"Not?A_Brand\";v=\"24\", \"Google Chrome\";v=\"152\"");

                    var response = await _httpClient.SendAsync(
                        req,
                        cancellationToken);

                    //var html = await responseMessage.Content.ReadAsStringAsync(cancellationToken);

                    //using var response = await _httpClient.GetAsync(
                    //    imageUrl,
                    //    HttpCompletionOption.ResponseHeadersRead,
                    //    cancellationToken);

                    response.EnsureSuccessStatusCode();

                    var data = await response.Content.ReadAsByteArrayAsync(
                        cancellationToken);

                    var extension = DetectExtension(
                        imageUrl,
                        response.Content.Headers.ContentType?.MediaType);

                    results[index - 1] = new PageDownloadResult
                    {
                        Index = index,
                        Data = data,
                        Extension = extension
                    };
                }
                catch (Exception ex)
                {
                    results[index - 1] = new PageDownloadResult
                    {
                        Index = index,
                        Error = $"{imageUrl} ({ex.Message})"
                    };
                }
            }
            finally
            {
                semaphore.Release();
            }
        }

        private static async Task CreateCbzAsync(
            IReadOnlyList<PageDownloadResult> pages,
            string cbzPath,
            CancellationToken cancellationToken)
        {
            await using var fileStream = new FileStream(
                cbzPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true);

            using var archive = new ZipArchive(
                fileStream,
                ZipArchiveMode.Create);

            for (var i = 0; i < pages.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var page = pages[i];

                var fileName =
                    $"{page.Index:000}{page.Extension}";

                var entry = archive.CreateEntry(
                    fileName,
                    CompressionLevel.NoCompression);

                await using var entryStream = entry.Open();

                await entryStream.WriteAsync(
                    page.Data!,
                    cancellationToken);
            }
        }

        private static List<ImageUrl> ExtractImageUrls(string html)
        {
            var pattern =
                @"rm_h\.readerInit\([^,]+,\s*(\[\[.*?\]\])";

            var match = Regex.Match(
                html,
                pattern,
                RegexOptions.Singleline);

            if (!match.Success)
            {
                throw new InvalidOperationException(
                    "Массив страниц не найден. Вероятно, формат сайта изменился.");
            }

            var data = match.Groups[1].Value;

            var imageMatches = Regex.Matches(
                data,
                @"\['(https?://[^']+)','',""([^""]+)""");

            var result = new List<ImageUrl>(
                imageMatches.Count);

            foreach (Match imageMatch in imageMatches)
            {
                result.Add(new ImageUrl(
                    imageMatch.Groups[1].Value,
                    imageMatch.Groups[2].Value));
            }

            return result;
        }

        private static string BuildImageUrl(
            string baseUrl,
            string path)
        {
            if (Uri.TryCreate(
                    path,
                    UriKind.Absolute,
                    out var absoluteUri) &&
                (absoluteUri.Scheme == Uri.UriSchemeHttp ||
                 absoluteUri.Scheme == Uri.UriSchemeHttps))
            {
                return absoluteUri.ToString();
            }

            return baseUrl + path;
        }

        private static string DetectExtension(
            string imageUrl,
            string? contentType)
        {
            if (Uri.TryCreate(
                    imageUrl,
                    UriKind.Absolute,
                    out var uri))
            {
                var extension = Path.GetExtension(uri.AbsolutePath)
                    .ToLowerInvariant();

                if (AllowedExtensions.Contains(extension))
                {
                    return extension switch
                    {
                        ".jpeg" => ".jpg",
                        ".wepb" => ".webp",
                        _ => extension
                    };
                }
            }

            if (!string.IsNullOrWhiteSpace(contentType))
            {
                var mime = contentType
                    .Split(';', 2)[0]
                    .Trim();

                if (ContentTypeToExtension.TryGetValue(
                        mime,
                        out var extension))
                {
                    return extension;
                }
            }

            return ".jpg";
        }

        private static string NormalizeCbzFileName(
            string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                fileName = "chapter.cbz";

            if (!fileName.EndsWith(
                    ".cbz",
                    StringComparison.OrdinalIgnoreCase))
            {
                fileName += ".cbz";
            }

            return fileName;
        }

        private static int CountCompleted(
            PageDownloadResult[] results)
        {
            return results.Count(x =>
                x.Data is not null ||
                x.Error is not null);
        }

        private sealed record ImageUrl(
            string BaseUrl,
            string Path);

        private sealed class PageDownloadResult
        {
            public int Index { get; init; }

            public byte[]? Data { get; init; }

            public string? Extension { get; init; }

            public string? Error { get; init; }
        }
    }

    public sealed class DownloadResult
    {
        public int Total { get; init; }

        public int Saved { get; init; }

        public IReadOnlyList<string> Failed { get; init; } =
            Array.Empty<string>();

        public string? CbzPath { get; init; }
    }
}
