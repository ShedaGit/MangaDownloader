using System.IO.Compression;
using MangaDownloader.Models;

namespace MangaDownloader.Core
{
    public sealed class CbzWriter
    {
        public async Task WriteAsync(
            string filename,
            IReadOnlyList<PackedFile> files,
            IProgress<ProgressInfo>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (files.Count == 0)
                throw new ArgumentException(
                    "No files to pack.",
                    nameof(files));

            await using var stream = new FileStream(
                filename,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true);

            using var archive = new ZipArchive(
                stream,
                ZipArchiveMode.Create);

            var count = 0;
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var entry = archive.CreateEntry(
                    file.Name,
                    CompressionLevel.Fastest);

                await using var entryStream = entry.Open();

                await entryStream.WriteAsync(
                    file.Data,
                    cancellationToken);

                count++;
                progress?.Report(new ProgressInfo(count, files.Count));
            }
        }
    }

    public sealed class PackedFile
    {
        public string Name { get; init; } = "";

        public byte[] Data { get; init; } = [];
    }
}