using System.Text.Json.Serialization;

namespace MangaDownloader.Models
{
    public sealed class MangaChaptersResponse
    {
        [JsonPropertyName("data")]
        public List<MangaChapterDto> Data { get; set; } = [];
    }

    public sealed class MangaChapterDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("item_number")]
        public int ItemNumber { get; set; }

        [JsonPropertyName("volume")]
        public string Volume { get; set; } = "";

        [JsonPropertyName("number")]
        public string Number { get; set; } = "";

        [JsonPropertyName("number_secondary")]
        public string NumberSecondary { get; set; } = "";

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("branches_count")]
        public int BranchesCount { get; set; }

        [JsonPropertyName("branches")]
        public List<MangaChapterBranchDto> Branches { get; set; } = [];

        [JsonPropertyName("bundle_id")]
        public int? BundleId { get; set; }
    }

    public sealed class MangaChapterBranchDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("branch_id")]
        public int? BranchId { get; set; }

        [JsonPropertyName("created_at")]
        public DateTime CreatedAt { get; set; }

        [JsonPropertyName("teams")]
        public List<MangaTeamDto> Teams { get; set; } = [];

        [JsonPropertyName("expired_type")]
        public int ExpiredType { get; set; }
    }

    public sealed class MangaTeamDto
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("slug")]
        public string Slug { get; set; } = "";

        [JsonPropertyName("slug_url")]
        public string SlugUrl { get; set; } = "";

        [JsonPropertyName("model")]
        public string Model { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";
    }

    public sealed class MangaChapterResponse
    {
        [JsonPropertyName("data")]
        public MangaChapterContent Data { get; set; } = null!;
    }

    public sealed class MangaChapterContent
    {
        //[JsonPropertyName("id")]
        //public int Id { get; set; }

        //[JsonPropertyName("volume")]
        //public string Volume { get; set; } = "";

        //[JsonPropertyName("number")]
        //public string Number { get; set; } = "";

        //[JsonPropertyName("number_secondary")]
        //public string NumberSecondary { get; set; } = "";

        //[JsonPropertyName("name")]
        //public string? Name { get; set; }

        //[JsonPropertyName("slug")]
        //public string Slug { get; set; } = "";

        //[JsonPropertyName("branch_id")]
        //public int? BranchId { get; set; }

        //[JsonPropertyName("manga_id")]
        //public int MangaId { get; set; }

        [JsonPropertyName("pages")]
        public List<MangaPageDto> Pages { get; set; } = [];

        [JsonPropertyName("restricted_view")]
        public RestrictedView? RestrictedView { get; set; }
    }

    public class RestrictedView
    {
        [JsonPropertyName("is_open")]
        public bool? IsOpen { get; set; }

        //[JsonPropertyName("price")]
        //public int? Price { get; set; }

        //[JsonPropertyName("expired_at")]
        //public DateTime? ExpiredAt { get; set; }

        //[JsonPropertyName("can_open_with_content_key")]
        //public bool? CanOpenWithContentKey { get; set; }
    }


    public sealed class MangaPageDto
    {
        //[JsonPropertyName("id")]
        //public int Id { get; set; }

        //[JsonPropertyName("image")]
        //public string Image { get; set; } = "";

        //[JsonPropertyName("slug")]
        //public int Slug { get; set; }

        //[JsonPropertyName("external")]
        //public int External { get; set; }

        //[JsonPropertyName("chunks")]
        //public int Chunks { get; set; }

        //[JsonPropertyName("chapter_id")]
        //public int ChapterId { get; set; }

        [JsonPropertyName("url")]
        public string Url { get; set; } = "";

        //[JsonPropertyName("height")]
        //public int Height { get; set; }

        //[JsonPropertyName("width")]
        //public int Width { get; set; }

        //[JsonPropertyName("ratio")]
        //public string Ratio { get; set; } = "";
    }

    public sealed class MangaBookmarksResponse
    {
        [JsonPropertyName("data")]
        public List<MangaBookmark> Data { get; set; } = [];
    }

    public sealed class MangaBookmark
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; } = null!;

        [JsonPropertyName("media_id")]
        public int? MediaId { get; set; }

        [JsonPropertyName("item_id")]
        public int ItemId { get; set; }

        [JsonPropertyName("progress")]
        public string Progress { get; set; } = null!;

        [JsonPropertyName("status")]
        public int Status { get; set; }

        [JsonPropertyName("media")]
        public MangaMedia? Media { get; set; }

        [JsonPropertyName("item")]
        public object? Item { get; set; }

        [JsonPropertyName("rating")]
        public object? Rating { get; set; }
    }

    public sealed class MangaMedia
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = null!;

        [JsonPropertyName("rus_name")]
        public string? RusName { get; set; }

        [JsonPropertyName("eng_name")]
        public string? EngName { get; set; }

        [JsonPropertyName("model")]
        public string Model { get; set; } = null!;

        [JsonPropertyName("slug")]
        public string Slug { get; set; } = null!;

        [JsonPropertyName("slug_url")]
        public string SlugUrl { get; set; } = null!;

        [JsonPropertyName("site")]
        public int Site { get; set; }

        [JsonPropertyName("close_view")]
        public int CloseView { get; set; }

        [JsonPropertyName("is_licensed")]
        public bool IsLicensed { get; set; }

        [JsonPropertyName("content_marking")]
        public List<object> ContentMarking { get; set; } = [];

        [JsonPropertyName("status")]
        public MangaStatus? Status { get; set; }

        [JsonPropertyName("releaseDateString")]
        public string ReleaseDateString { get; set; } = null!;
    }

    public sealed class MangaStatus
    {
        [JsonPropertyName("id")]
        public int? Id { get; set; }

        [JsonPropertyName("label")]
        public string? Label { get; set; } = null!;
    }
}
