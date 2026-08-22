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
