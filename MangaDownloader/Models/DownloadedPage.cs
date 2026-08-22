using MangaDownloader.Core;

namespace MangaDownloader.Models
{
    public sealed class DownloadedPage
    {
        public int Page { get; init; }

        public byte[] Data { get; init; } = [];
    }

    public sealed record DownloadProgress(
        int Page,
        int Current,
        int Total,
        Exception? Error);

    public sealed record ProgressInfo(
        int Current,
        int Total);
}
