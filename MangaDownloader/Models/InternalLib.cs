namespace MangaDownloader.Models
{
    public sealed class MangaLibChapter
    {
        public string Title { get; init; } = "";

        public double Number { get; init; }

        public string NumberRaw { get; init; } = "";

        public string Volume { get; init; } = "";

        public string? Name { get; init; }

        public string Language { get; init; } = "";

        public IReadOnlyList<MangaBranch> Branches { get; init; } = [];
    }

    public sealed class MangaLibMeta
    {
        public string Slug { get; set; } = "";

        public string? ReleaseStatus { get; set; }

        public string? TranslationStatus { get; set; }

        public string? Summary { get; set; }

        public List<string> Genres { get; set; } = [];

        public List<string> Tags { get; set; } = [];
    }

    public sealed class MangaBranch
    {
        public int Id { get; init; }

        public int? BranchId { get; init; }

        public IReadOnlyList<MangaTeam> Teams { get; init; } = [];
    }

    public sealed class MangaTeam
    {
        public int Id { get; init; }

        public string Name { get; init; } = "";
    }

    public sealed class MangaLibChapterContent
    {
        public string Title { get; init; } = "";

        public string? Name { get; init; }

        public string? Translators { get; init; }

        public string Volume { get; init; } = "";

        public double Number { get; init; }

        public string NumberRaw { get; init; } = "";

        public string Language { get; init; } = "";

        public IReadOnlyList<MangaLibPage> Pages { get; init; } = [];

        public bool? IsOpen { get; init; }
    }

    public sealed class MangaLibPage
    {
        public int Number { get; init; }

        public string Url { get; init; } = "";
    }
}
