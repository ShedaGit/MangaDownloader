using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using MangaDownloader.Extensions;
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

        public async Task<IReadOnlyList<MangaLibChapter>> GetChaptersAsync(DownloadMeta meta, CancellationToken cancellationToken = default)
        {
            MangaChaptersResponse? feed;
            if (TryMapSpecialValue(meta.SpecialValue, out var specialApi))
            {
                var request = new HttpRequestMessage(HttpMethod.Get, $"{specialApi.BaseUrl}/manga/{Uri.EscapeDataString(meta.Slug)}/chapters");

                request.Headers.Referrer = new Uri(specialApi.Referer);

                var siteId = specialApi.SideId.ToString();

                request.Headers.TryAddWithoutValidation(
                    "site-id",
                    siteId);

                if (!string.IsNullOrWhiteSpace(_Options.Token))
                {
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            _Options.Token);
                }

                var response = await _httpClient.SendAsync(
                    request,
                    cancellationToken);

                response.EnsureSuccessStatusCode();

                feed = await response.Content.ReadFromJsonAsync<
                    MangaChaptersResponse>(
                    cancellationToken);
            }
            else
            {
                using var request = CreateRequest(
                    $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(meta.Slug)}/chapters",
                    _Options.BaseReferer);

                var response = await _httpClient.SendAsync(
                    request,
                    cancellationToken);

                response.EnsureSuccessStatusCode();

                feed = await response.Content.ReadFromJsonAsync<
                    MangaChaptersResponse>(
                    cancellationToken);
            }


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
                    Title = meta.Title,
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
            DownloadMeta meta,
            MangaLibChapter chapter,
            MangaBranch branch,
            CancellationToken cancellationToken = default)
        {
            string imageServer = _Options.ImageServer;

            MangaChapterResponse? feed;
            if (TryMapSpecialValue(meta.SpecialValue, out var specialApi))
            {
                var url =
                    $"{specialApi.BaseUrl}/manga/{Uri.EscapeDataString(meta.Slug)}/chapter" +
                        $"?number={Uri.EscapeDataString(chapter.NumberRaw)}" +
                        $"&volume={Uri.EscapeDataString(chapter.Volume)}";

                if (branch.BranchId is not null)
                    url += $"&branch_id={branch.BranchId}";

                var request = new HttpRequestMessage(HttpMethod.Get, url);

                request.Headers.Referrer = new Uri(specialApi.Referer);

                var siteId = specialApi.SideId.ToString();

                request.Headers.TryAddWithoutValidation(
                    "site-id",
                    siteId);

                if (!string.IsNullOrWhiteSpace(_Options.Token))
                {
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer",
                            _Options.Token);
                }

                var response = await _httpClient.SendAsync(
                    request,
                    cancellationToken);

                response.EnsureSuccessStatusCode();

                feed = await response.Content.ReadFromJsonAsync<
                    MangaChapterResponse>(
                    cancellationToken);

                imageServer = specialApi.ImageServer;
            }
            else
            {
                var url =
                    $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(meta.Slug)}/chapter" +
                        $"?number={Uri.EscapeDataString(chapter.NumberRaw)}" +
                        $"&volume={Uri.EscapeDataString(chapter.Volume)}";

                if (branch.BranchId is not null)
                    url += $"&branch_id={branch.BranchId}";

                using var request = CreateRequest(url, _Options.BaseReferer);

                var response = await _httpClient.SendAsync(
                    request,
                    cancellationToken);

                response.EnsureSuccessStatusCode();

                feed = await response.Content.ReadFromJsonAsync<
                    MangaChapterResponse>(
                    cancellationToken);
            }

            //var raw = await response.Content.ReadAsStringAsync(
            //        cancellationToken);

            if (feed?.Data?.Pages is null)
                throw new InvalidOperationException(
                    "Invalid MangaLib chapter response.");

            var pages = feed.Data.Pages
                .Select((page, index) => new MangaLibPage
                {
                    Number = index + 1,
                    Url = imageServer + page.Url
                })
                .ToList();

            return new MangaLibChapterContent
            {
                Title = chapter.Title,
                Name = chapter.Name,
                Translators = TranslationSelector.GetTranslators(branch),
                Volume = chapter.Volume,
                Number = chapter.Number,
                Language = "ru",
                Pages = pages,
                IsOpen = feed.Data.RestrictedView?.IsOpen,
            };
        }

        public async Task<string> GetTitleAsync(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = mangaUrl.GetSeriesSlug();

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

            return title.SanitizeTitle();
        }

        public async Task<MangaLibMeta> GetMetaAsync(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = mangaUrl.GetSeriesSlug();

            using var request = CreateRequest(
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}" +
                $"?fields{Uri.EscapeDataString("[")}0{Uri.EscapeDataString("]")}=manga_status_id" +
                $"&fields{Uri.EscapeDataString("[")}1{Uri.EscapeDataString("]")}=status_id" +
                $"&fields{Uri.EscapeDataString("[")}2{Uri.EscapeDataString("]")}=summary" +
                $"&fields{Uri.EscapeDataString("[")}3{Uri.EscapeDataString("]")}=genres" +
                $"&fields{Uri.EscapeDataString("[")}4{Uri.EscapeDataString("]")}=tags",
                mangaUrl);

            var response = await _httpClient.SendAsync(
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            //var raw = await response.Content.ReadAsStringAsync(cancellationToken);

            var feed = await response.Content.ReadFromJsonAsync<MangaResponse>(
                cancellationToken);

            if (feed?.Data is null)
                throw new InvalidOperationException("Invalid MangaLib response.");

            return new()
            {
                Slug = slug,
                ReleaseStatus = feed.Data.Status?.Label,
                TranslationStatus = feed.Data.TranslationStatus?.Label,
                Summary = GetSummaryText(feed.Data.Summary).NullIfEmptyOfWhiteSpace(),
                Genres = MangaTagsToArray(feed.Data.Genres),
                Tags = MangaTagsToArray(feed.Data.Tags),
            };
        }

        public async Task<IReadOnlyList<MangaLibChapter>> GetChaptersAsync(
            string mangaUrl,
            CancellationToken cancellationToken = default)
        {
            var slug = mangaUrl.GetSeriesSlug();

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
            var slug = mangaUrl.GetSeriesSlug();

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
            var slug = mangaUrl.GetSeriesSlug();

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
            var slug = mangaUrl.GetSeriesSlug();

            var url =
                $"{_Options.BaseUrl}/manga/{Uri.EscapeDataString(slug)}/chapter" +
                $"?number={Uri.EscapeDataString(chapter.NumberRaw)}" +
                $"&volume={Uri.EscapeDataString(chapter.Volume)}";

            if (branch.BranchId is not null)
                url += $"&branch_id={branch.BranchId}";

            using var request = CreateRequest(url, mangaUrl);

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

            return new MangaLibChapterContent
            {
                Title = chapter.Title,
                Name = chapter.Name,
                Translators = TranslationSelector.GetTranslators(branch),
                Volume = chapter.Volume,
                Number = chapter.Number,
                Language = "ru",
                Pages = pages,
                IsOpen = feed.Data.RestrictedView?.IsOpen,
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

            using var request = CreateRequest(url, _Options.BaseReferer);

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

            var siteId = _Options.SiteId.ToString();

            request.Headers.TryAddWithoutValidation(
                "site-id",
                siteId);

            if (!string.IsNullOrWhiteSpace(_Options.Token))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        _Options.Token);
            }

            return request;
        }

        List<string> MangaTagsToArray(List<MangaTag> mangaTags)
            => [.. mangaTags.Select(t => t.Name.NullIfEmptyOfWhiteSpace())
                .Where(n => n is not null)
                .Select(n => n.NotNull())];

        string GetSummaryText(Summary? document)
        {
            if (document?.Content is null)
                return string.Empty;

            var sb = new StringBuilder();

            AppendText(document.Content, sb);

            return sb.ToString();
        }

        void AppendText(IEnumerable<DocumentNode> nodes, StringBuilder sb)
            {
            foreach (var node in nodes)
            {
                switch (node.Type)
                {
                    case "text":
                        if (node.Text is not null)
                            sb.Append(node.Text);
                        break;

                    case "paragraph":
                        AppendContent(node, sb);
                        sb.AppendLine();
                        break;

                    default:
                        AppendContent(node, sb);
                        break;
                }
            }
            }

        void AppendContent(DocumentNode node, StringBuilder sb)
        {
            if (node.Content is not null)
                AppendText(node.Content, sb);
        }

        /// <summary>
        /// Crotch for a different base url, in basically the same manga provider.
        /// 
        /// TODO make proper base url change
        /// </summary>
        bool TryMapSpecialValue(string? specialValue, [NotNullWhen(true)] out SpecialApi? specialApi)
        {
            specialApi = null;

            var value = specialValue.NullIfEmptyOfWhiteSpace();

            if (value is null)
                return false;

            specialApi = value switch
        {
                "slashlib" => new SpecialApi("https://hapi.hentaicdn.org/api", "https://img2.hentaicdn.org", "https://v2.shlib.life/", 2),
                "hentailib" => new SpecialApi("https://hapi.hentaicdn.org/api", "https://img2h.hentaicdn.org", "https://hentailib.me/", 4),
                _ => throw new NotSupportedException($"Value '{value}' is not supported")
            };

            return true;
        }

        public string GetReferer(string? specialValue)
        {
            if (TryMapSpecialValue(specialValue, out var special))
                return special.Referer;
            else
                return _Options.BaseReferer;
        }

        record SpecialApi(string BaseUrl, string ImageServer, string Referer, int SideId);
    }
}