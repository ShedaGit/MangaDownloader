using System.Text.Json.Serialization;

namespace MangaDownloader.Models
{
    public class Book
    {
        [JsonPropertyName("volumes")]
        public List<Volume> Volumes { get; set; } = [];
    }

    public class Volume
    {
        [JsonPropertyName("volume")]
        public int VolumeNumber { get; set; }

        [JsonPropertyName("chapters")]
        public List<Chapter> Chapters { get; set; } = [];
    }

    public class Chapter
    {
        [JsonPropertyName("number")]
        public double Number { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("date")]
        public string? Date { get; set; }

        [JsonPropertyName("url")]
        public string Url { get; set; } = string.Empty;
    }
}
