using System.IO.Compression;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Core
{
    public sealed class CbzWriter
    {
        readonly ArchiveOptions _Options;

        public CbzWriter(ArchiveOptions options)
        {
            _Options = options;
        }

        public async Task WriteAsync(string filename, IReadOnlyList<PackedFile> files, IProgress<ProgressInfo>? progress = null, CancellationToken cancellationToken = default)
        {
            if (files.Count == 0)
                throw new ArgumentException("No files to pack.", nameof(files));

            var path = Path.GetDirectoryName(filename);
            ArgumentNullException.ThrowIfNull(path);

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            await using var stream = new FileStream(
                filename,
                _Options.Overwrite ? FileMode.OpenOrCreate : FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true);

            using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

            var count = 0;
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var entry = archive.CreateEntry(file.Name, CompressionLevel.Fastest);

                await using var entryStream = entry.Open();

                await entryStream.WriteAsync(file.Data, cancellationToken);

                count++;
                progress?.Report(new ProgressInfo(count, files.Count));
            }
        }
    }
}