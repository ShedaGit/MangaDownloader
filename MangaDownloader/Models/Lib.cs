using System.Text.Json.Serialization;

namespace MangaDownloader.Models
{
    public sealed class MangaResponse
    {
        [JsonPropertyName("data")]
        public MangaData? Data { get; set; }
    }

    public sealed class MangaData
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("rus_name")]
        public string? RusName { get; set; }

        [JsonPropertyName("status")]
        public MangaStatus? Status { get; set; }

        [JsonPropertyName("scanlateStatus")]
        public TranslationStatus? TranslationStatus { get; set; }

        [JsonPropertyName("summary")]
        public Summary? Summary { get; set; }

        [JsonPropertyName("genres")]
        public List<MangaTag> Genres { get; set; } = [];

        [JsonPropertyName("tags")]
        public List<MangaTag> Tags { get; set; } = [];
    }

    public sealed class MangaTag
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    public sealed class Summary
    {
        [JsonPropertyName("type")]
        public string? Type { get; init; }

        [JsonPropertyName("content")]
        public List<DocumentNode> Content { get; init; } = [];
    }

    public sealed class DocumentNode
    {
        [JsonPropertyName("type")]
        public string? Type { get; init; }

        [JsonPropertyName("text")]
        public string? Text { get; init; }

        [JsonPropertyName("content")]
        public List<DocumentNode>? Content { get; init; }
    }

    public sealed class TranslationStatus
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("label")]
        public string Label { get; set; } = null!;
    }

    public sealed class MangaLibChaptersResponse
    {
        [JsonPropertyName("data")]
        public List<MangaLibChapterDto>? Data { get; set; }
    }

    public sealed class MangaLibChapterDto
    {
        [JsonPropertyName("volume")]
        public string Volume { get; set; } = "";

        [JsonPropertyName("number")]
        public string Number { get; set; } = "";

        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    public sealed class MangaLibChapterResponse
    {
        [JsonPropertyName("data")]
        public MangaLibChapterData? Data { get; set; }
    }

    public sealed class MangaLibChapterData
    {
        [JsonPropertyName("pages")]
        public List<MangaLibPageDto>? Pages { get; set; }
    }

    public sealed class MangaLibPageDto
    {
        [JsonPropertyName("url")]
        public string Url { get; set; } = "";
    }
}
