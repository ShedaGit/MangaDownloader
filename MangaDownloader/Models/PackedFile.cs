namespace MangaDownloader.Models
{
    public sealed class PackedFile
    {
        public string Name { get; init; } = "";

        public byte[] Data { get; init; } = [];
    }
}