using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MangaDownloader.Models;

namespace MangaDownloader.Sites
{
    public sealed class MangaLibClient
    {
        const string _ApiBaseUrl =
            "https://api2.mangalib.me/api";
            //"https://api.cdnlibs.org/api";
        const string _ImageServer = "https://img2.imglib.info";
        readonly string _Token =
            "";

        readonly HttpClient _httpClient;

        public MangaLibClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<string> GetTitleAsync(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            using var request = CreateRequest(
                $"{_ApiBaseUrl}/manga/{Uri.EscapeDataString(slug)}",
                mangaUrl);

            var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var feed = await response.Content.ReadFromJsonAsync<MangaResponse>(
                cancellationToken);

            if (feed?.Data is null)
                throw new InvalidOperationException("Invalid MangaLib response.");

            var title = !string.IsNullOrWhiteSpace(feed.Data.RusName)
                ? feed.Data.RusName
                : feed.Data.Name;

            if (string.IsNullOrWhiteSpace(title))
                throw new InvalidOperationException("Manga title is empty.");

            return SanitizeTitle(title);
        }

        public async Task<IReadOnlyList<MangaLibChapter>> GetChaptersAsync(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            using var request = CreateRequest(
                $"{_ApiBaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapters",
                mangaUrl);

            var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var feed = await response.Content.ReadFromJsonAsync<
                MangaLibChaptersResponse>(
                cancellationToken);

            if (feed?.Data is null)
                throw new InvalidOperationException(
                    "Invalid MangaLib chapters response.");

            var result = new List<MangaLibChapter>();

            foreach (var chapter in feed.Data)
            {
                if (!double.TryParse(
                        chapter.Number,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var number))
                {
                    //TODO?
                    continue;
                }

                result.Add(new MangaLibChapter
                {
                    Number = number,
                    NumberRaw = chapter.Number,
                    Volume = chapter.Volume,
                    Title = chapter.Name,
                    Language = "ru"
                });
            }

            return result;
        }

        public async Task<MangaLibChapterContent> GetChapterAsync(
            string mangaUrl,
            MangaLibChapter chapter,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            var url =
                $"{_ApiBaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapter" +
                $"?number={Uri.EscapeDataString(chapter.NumberRaw)}" +
                $"&volume={Uri.EscapeDataString(chapter.Volume)}";

            using var request = CreateRequest(url, mangaUrl);

            var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var feed = await response.Content.ReadFromJsonAsync<
                MangaLibChapterResponse>(
                cancellationToken);

            if (feed?.Data?.Pages is null)
                throw new InvalidOperationException(
                    "Invalid MangaLib chapter response.");

            var pages = feed.Data.Pages
                .Select((page, index) => new MangaLibPage
                {
                    Number = index + 1,
                    Url = _ImageServer + page.Url
                })
                .ToList();

            return new MangaLibChapterContent
            {
                Title = chapter.Title,
                Number = chapter.Number,
                Language = "ru",
                Pages = pages
            };
        }

        public async Task<IReadOnlyList<MangaLibChapter>> GetChaptersV2Async(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            using var request = CreateRequest(
                $"{_ApiBaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapters",
                mangaUrl);

            var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var feed = await response.Content.ReadFromJsonAsync<
                MangaChaptersResponse>(
                cancellationToken);

            if (feed?.Data is null)
                throw new InvalidOperationException(
                    "Invalid MangaLib chapters response.");

            var result = new List<MangaLibChapter>();

            foreach (var chapter in feed.Data)
            {
                if (!double.TryParse(
                        chapter.Number,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var number))
                {
                    //TODO?
                    continue;
                }

                result.Add(new MangaLibChapter
                {
                    Number = number,
                    NumberRaw = chapter.Number,
                    Volume = chapter.Volume,
                    Title = chapter.Name,
                    Language = "ru",
                    Branches = [.. chapter.Branches.Select(branch => new MangaBranch()
                {
                    Id = branch.Id,
                    BranchId = branch.BranchId,
                    Teams = [.. branch.Teams.Select(team => new MangaTeam()
                    {
                        Id = team.Id,
                        Name = team.Name,
                    })]
                })]
                });
            }

            return result;
        }

        public async Task<MangaLibChapterContent> GetChapterV2Async(
            string mangaUrl,
            MangaLibChapter chapter,
            MangaBranch branch,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            var url =
                $"{_ApiBaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapter" +
                $"?number={Uri.EscapeDataString(chapter.NumberRaw)}" +
                $"&volume={Uri.EscapeDataString(chapter.Volume)}";

            if (branch.BranchId is not null)
                url += $"&branch_id={branch.BranchId}";

            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                url);

            request.Headers.Referrer = new Uri(mangaUrl);

            using var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var feed =
                await response.Content.ReadFromJsonAsync<MangaChapterResponse>(
                    cancellationToken);

            if (feed?.Data?.Pages is null)
                throw new InvalidOperationException(
                    "Invalid MangaLib chapter response.");

            var pages = feed.Data.Pages
                .Select((page, index) => new MangaLibPage
                {
                    Number = index + 1,
                    Url = _ImageServer + page.Url
                })
                .ToList();

            var translators = string.Join(" | ", branch.Teams.Select(team => team.Name));

            if (TranslationSelector.IsUnknownTranslators(translators))
                translators = null;

            return new MangaLibChapterContent
            {
                Title = chapter.Title,
                Translators = translators,
                Number = chapter.Number,
                Language = "ru",
                Pages = pages
            };
        }

        HttpRequestMessage CreateRequest(
           string url,
           string referer)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);

            request.Headers.Referrer = new Uri(referer);

            request.Headers.TryAddWithoutValidation(
                "site-id",
                "1");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    _Token);

            return request;
        }

        static string GetSeriesSlug(string url)
        {
            var match = Regex.Match(
                url,
                @"\/manga\/([^/?#]+)",
                RegexOptions.IgnoreCase);

            if (!match.Success)
            {
                throw new ArgumentException(
                    $"Could not find manga slug in URL: {url}",
                    nameof(url));
            }

            return match.Groups[1].Value;
        }

        static string SanitizeTitle(string title)
        {
            var invalidChars = Path.GetInvalidFileNameChars();

            return string.Concat(
                    title.Select(c =>
                        invalidChars.Contains(c) ? '_' : c))
                .Trim();
        }
    }
}