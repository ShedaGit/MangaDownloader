using System.IO.Compression;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Core
{
    public sealed class CbzWriter
    {
        readonly OutputPathBuilder _OutputPathBuilder;
        readonly ArchiveOptions _Options;

        public CbzWriter(ArchiveOptions options)
        {
            _OutputPathBuilder = new(options);
            _Options = options;
        }

        public async Task WriteAsync(MangaLibChapterContent content, ChapterPack chapterPack, IProgress<ProgressInfo>? progress = null, CancellationToken cancellationToken = default)
        {
            if (chapterPack.ConvertedFiles.Count == 0)
                throw new ArgumentException("No converted files to pack.", nameof(chapterPack));

            if (_Options.SaveSourceManga && chapterPack.SourceFiles.Count == 0)
                throw new ArgumentException("No source files to pack.", nameof(chapterPack));

            await WriteArchiveAsync(_OutputPathBuilder.BuildChapterPath(content), chapterPack.ConvertedFiles, progress, cancellationToken);

            if (_Options.SaveSourceManga)
            {
                Console.WriteLine("Saving source");
                await WriteArchiveAsync(_OutputPathBuilder.BuildSourceChapterPath(content), chapterPack.SourceFiles, progress, cancellationToken);
            }
        }

        async Task WriteArchiveAsync(string outputPath, IReadOnlyList<PackedFile> files, IProgress<ProgressInfo>? progress, CancellationToken cancellationToken)
        {
            var directory = Path.GetDirectoryName(outputPath);
            ArgumentNullException.ThrowIfNull(directory);

            Directory.CreateDirectory(directory);

            await using var stream = new FileStream(
                outputPath,
                _Options.Overwrite
                    ? FileMode.Create
                    : FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true);

            using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

            for (var i = 0; i < files.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var file = files[i];

                var entry = archive.CreateEntry(file.Name, CompressionLevel.Fastest);

                await using var entryStream = entry.Open();

                await entryStream.WriteAsync(file.Data, cancellationToken);

                progress?.Report(new ProgressInfo(i + 1, files.Count));
            }

            Console.WriteLine($"Saved as: {outputPath}");
            Console.WriteLine();
        }
    }
}