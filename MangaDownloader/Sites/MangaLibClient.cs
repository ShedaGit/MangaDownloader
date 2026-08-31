using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Sites
{
    public sealed class MangaLibClient
    {
        readonly HttpClient _httpClient;
        readonly ApiOptions _Options;

        public MangaLibClient(HttpClient httpClient, ApiOptions options)
        {
            _httpClient = httpClient;
            _Options = options;
        }

        public async Task<string> GetTitleAsync(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            using var request = CreateRequest(
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}",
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
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapters",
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
                    Console.WriteLine("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");
                    Console.WriteLine($"Unable to parse number {chapter.Number}");
                    Console.WriteLine("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");
                    continue;
                }

                result.Add(new MangaLibChapter
                {
                    Number = number,
                    NumberRaw = chapter.Number,
                    Volume = chapter.Volume,
                    Name = chapter.Name,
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
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapter" +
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
                    Url = _Options.ImageServer + page.Url
                })
                .ToList();

            return new MangaLibChapterContent
            {
                Name = chapter.Name,
                Number = chapter.Number,
                Language = "ru",
                Pages = pages
            };
        }

        public async Task<IReadOnlyList<MangaLibChapter>> GetChaptersV2Async(
            string mangaUrl,
            string title,
            CancellationToken cancellationToken = default)
        {
            var slug = GetSeriesSlug(mangaUrl);

            using var request = CreateRequest(
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapters",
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
                    Console.WriteLine("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");
                    Console.WriteLine($"Unable to parse number {chapter.Number}");
                    Console.WriteLine("!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!!");
                    continue;
                }

                result.Add(new MangaLibChapter
                {
                    Title = title,
                    Number = number,
                    NumberRaw = chapter.Number,
                    Volume = chapter.Volume,
                    Name = chapter.Name,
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
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapter" +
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
                    Url = _Options.ImageServer + page.Url
                })
                .ToList();

            var translators = string.Join(" & ", branch.Teams.Select(team => team.Name));

            if (TranslationSelector.IsUnknownTranslators(translators))
                translators = null;

            return new MangaLibChapterContent
            {
                Title = chapter.Title,
                Name = chapter.Name,
                Translators = translators,
                Volume = chapter.Volume,
                Number = chapter.Number,
                Language = "ru",
                Pages = pages
            };
        }

        public async Task<string> GetBookmarksJson(
            int status,
            int userId,
            int page,
            CancellationToken cancellationToken = default)
        {
            var url =
                $"{_Options.BaseUrl}/bookmarks" +
                $"?status={status}" +
                $"&user_id={userId}&sort_by=name&sort_type=desc&" +
                $"&page={page}";

            using var request = CreateRequest(url, "https://mangalib.me/");

            using var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }

        HttpRequestMessage CreateRequest(
           string url,
           string referer)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);

            request.Headers.Referrer = new Uri(referer);

            request.Headers.TryAddWithoutValidation(
                "site-id",
                _Options.SiteId.ToString());

            if (!string.IsNullOrWhiteSpace(_Options.Token))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        _Options.Token);
            }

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