namespace MangaDownloader.Models
{
    public sealed record ParsedChapter(string? Volume, double? Number);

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
