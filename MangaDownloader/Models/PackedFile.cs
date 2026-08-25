namespace MangaDownloader.Models
{
    public sealed class PackedFile
    {
        public string Name { get; init; } = "";

        public byte[] Data { get; init; } = [];
    }

    public sealed class ChapterPack
    {
        public IReadOnlyList<PackedFile> ConvertedFiles { get; init; } = [];

        public IReadOnlyList<PackedFile> SourceFiles { get; init; } = [];
    }
}