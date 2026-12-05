namespace MangaDownloader.Models
{
    public readonly record struct ChapterNumber(int Main, int Part) : IComparable<ChapterNumber>
    {
        public int CompareTo(ChapterNumber other)
        {
            var comparison = Main.CompareTo(other.Main);

            return comparison != 0
                ? comparison
                : Part.CompareTo(other.Part);
        }
    }

    public sealed record ParsedChapter(string? Volume, ChapterNumber? Number);

    public sealed record ChapterFile(string File, ParsedChapter Chapter);

    public sealed class VolumeGroup
    {
        public string Volume { get; }

        public List<ChapterFile> Files { get; } = [];

        public VolumeGroup(string volume)
        {
            Volume = volume;
        }
    }
}
