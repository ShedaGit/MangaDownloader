namespace MangaDownloader.Models
{
    public class FormattedImage
    {
        public int Page { get; set; }

        public ImageFormat SourceFormat { get; set; }

        public ImageFormat Format { get; set; }

        public byte[] Data { get; init; } = [];

        public byte[] SourceData { get; init; } = [];
    }
}
