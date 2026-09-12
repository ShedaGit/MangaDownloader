using System.Text.Json.Serialization;

namespace MangaDownloader.Models
{
    public sealed class DownloadState
    {
        public int Version { get; set; } = 1;

        public DateTimeOffset UpdatedAtUtc { get; set; }

        public Dictionary<Guid, MangaState> Mangas { get; set; } = [];
    }

    public record SimpleMangaState(string Title, string Slug, string? SpecialValue);

    public sealed class MangaState
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = "";

        public string Slug { get; set; } = "";

        public string? SpecialValue { get; set; }

        public MangaDownloadedStatus Status { get; set; } = new();

        public MangaCompletionStatus CompletionStatus { get; set; } = new();

        public string? Summary { get; set; }

        public List<string> Genres { get; set; } = [];

        public List<string> Tags { get; set; } = [];

        public HashSet<string> Branches { get; set; } = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);

        public List<DownloadedChapter> DownloadedChapters { get; set; } = [];

        [JsonIgnore]
        public List<SourceChapter> SourceChapters { get; set; } = [];

        [JsonIgnore]
        public bool SourceLoaded { get; set; } = false;
    }

    public sealed class MangaDownloadedStatus
    {
        public string Downloaded { get; set; } = "";

        public string Missing { get; set; } = "";

        public string Closed { get; set; } = "";

        public string MissingInSource { get; set; } = "";
    }

    public sealed class MangaCompletionStatus
    {
        public string? ReleaseStatus { get; set; }

        public string? TranslationStatus { get; set; }
    }

    public sealed class DownloadedChapter
    {
        public double Volume { get; set; }

        public double Number { get; set; }

        public string? NumberRaw { get; set; }

        public string? BranchId { get; set; }

        [JsonIgnore]
        public ChapterKey Key => new(
            Volume,
            Number,
            NumberRaw,
            BranchId);
    }

    public sealed class SourceChapter
    {
        public double Volume { get; init; }

        public double Number { get; init; }

        public string? NumberRaw { get; init; }

        public string? BranchId { get; init; }

        public bool IsOpen { get; init; }

        [JsonIgnore]
        public ChapterKey Key => new(
            Volume,
            Number,
            NumberRaw,
            BranchId);
    }

    public readonly record struct ChapterKey(
        double Volume,
        double Number,
        string? NumberRaw,
        string? BranchId);
}
