using System.IO.Compression;
using System.Text.RegularExpressions;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Core
{
    public sealed class MangaArchiveConverter
    {
        readonly ArchiveConverterOptions _Options;

        public MangaArchiveConverter(ArchiveConverterOptions options)
        {
            _Options = options;
        }

        public async Task ConvertAsync(CancellationToken cancellationToken = default)
        {
            var directories = Directory
                .EnumerateDirectories(_Options.InputDirectory)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (directories.Length > 0)
            {
                foreach (var directory in directories)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    await ConvertMangaDirectoryAsync(directory, cancellationToken);
                }

                return;
            }

            await ConvertMangaDirectoryAsync(_Options.InputDirectory, cancellationToken);
        }

        async Task ConvertMangaDirectoryAsync(string inputDirectory, CancellationToken cancellationToken)
        {
            var inputFiles = Directory
                .EnumerateFiles(inputDirectory, "*", SearchOption.TopDirectoryOnly)
                .Where(IsArchive)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (inputFiles.Length == 0)
            {
                Console.WriteLine($"No archives found in: {inputDirectory}");
                return;
            }

            var mangaName = Path.GetFileName(inputDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

            var outputDirectoryByManga = Path.Combine(_Options.OutputDirectory, mangaName.Sanitize());

            Directory.CreateDirectory(outputDirectoryByManga);

            switch (_Options.SplitMode)
            {
                case ArchiveSplitMode.ByArchive:
                    await ConvertByArchiveAsync(inputFiles, outputDirectoryByManga, cancellationToken);

                    break;

                case ArchiveSplitMode.ByVolume:
                    await ConvertByVolumeAsync(inputFiles, outputDirectoryByManga, cancellationToken);

                    break;

                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        async Task ConvertByArchiveAsync(IReadOnlyList<string> files, string outputDirectoryByManga, CancellationToken cancellationToken)
        {
            foreach (var item in files)
            {
                await ConvertSingleArchiveAsync(item, outputDirectoryByManga, cancellationToken);
            }

            using var semaphore =
                new SemaphoreSlim(_Options.MaxConcurrency);

            var tasks = files.Select(async file =>
            {
                await semaphore.WaitAsync(cancellationToken);

                try
                {
                    await ConvertSingleArchiveAsync(file, outputDirectoryByManga, cancellationToken);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);
        }

        async Task ConvertSingleArchiveAsync(string inputFile, string outputDirectoryByManga, CancellationToken cancellationToken)
        {
            var archiveName = Path.GetFileNameWithoutExtension(inputFile);

            var outputDirectory = Path.Combine(outputDirectoryByManga, archiveName.Sanitize());

            Directory.CreateDirectory(outputDirectory);

            var outputPath = Path.Combine(outputDirectory, $"{archiveName}.{_Options.OutputExtension}");

            Console.WriteLine($"Converting: {Path.GetFileName(inputFile)}");

            await using var inputStream =
                new FileStream(
                    inputFile,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    64 * 1024,
                    useAsync: true);

            using var inputArchive = new ZipArchive(inputStream, ZipArchiveMode.Read);

            await using var outputStream =
                new FileStream(
                    outputPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    64 * 1024,
                    useAsync: true);

            using var outputArchive = new ZipArchive(outputStream, ZipArchiveMode.Create);

            foreach (var entry in GetImageEntries(inputArchive))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var outputName = BuildImageName(archiveName, entry.FullName, ImageLayout.Flat);

                await CopyEntryAsync(entry, outputArchive, outputName, cancellationToken);
            }

            Console.WriteLine($"Saved: {outputPath}");
        }

        async Task ConvertByVolumeAsync(IReadOnlyList<string> files, string outputDirectoryByManga, CancellationToken cancellationToken)
        {
            Console.WriteLine($"Processing {outputDirectoryByManga}");

            var groups =
                BuildVolumeGroups(files);

            using var semaphore =
                new SemaphoreSlim(_Options.MaxConcurrency);

            var tasks = groups.Select(async group =>
            {
                await semaphore.WaitAsync(cancellationToken);

                try
                {
                    await ConvertVolumeAsync(group, outputDirectoryByManga, cancellationToken);
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);
        }

        IReadOnlyList<VolumeGroup> BuildVolumeGroups(IReadOnlyList<string> files)
        {
            return _Options.VolumeMode switch
            {
                VolumeMode.ByName => BuildGroupsByName(files),
                VolumeMode.ByChapterCount => BuildGroupsByChapterCount(files),
                _ => throw new NotSupportedException($"{_Options.VolumeMode} is not supported")
            };
        }

        IReadOnlyList<VolumeGroup> BuildGroupsByName(IReadOnlyList<string> files)
        {
            var groups = new Dictionary<string, VolumeGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in files)
            {
                var name = Path.GetFileNameWithoutExtension(file);

                var parsed = ChapterNameParser.Parse(name);

                var volume =
                    parsed.Volume ?? "Unknown";

                if (!groups.TryGetValue(volume, out var group))
                {
                    group = new VolumeGroup(volume);
                    groups.Add(volume, group);
                }

                group.Files.Add(
                    new ChapterFile(
                        file,
                        parsed));
            }

            return groups.Values
                .OrderBy(x => VolumeComparerKey(x.Volume))
                .ToArray();
        }

        IReadOnlyList<VolumeGroup> BuildGroupsByChapterCount(IReadOnlyList<string> files)
        {
            var chapters = OrderChapters(
                files.Select(file =>
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    return new ChapterFile(file, ChapterNameParser.Parse(name));
                }))
                .ToArray();

            var groups = new List<VolumeGroup>();

            var volumeNumber = 1;

            for (var i = 0; i < chapters.Length; i += _Options.ChaptersPerVolume)
            {
                var group = new VolumeGroup(volumeNumber.ToString());

                var count = Math.Min(_Options.ChaptersPerVolume, chapters.Length - i);

                for (var j = 0; j < count; j++)
                    group.Files.Add(chapters[i + j]);

                groups.Add(group);

                volumeNumber++;
            }

            return groups;
        }

        static IOrderedEnumerable<ChapterFile> OrderChapters(IEnumerable<ChapterFile> chapters)
        {
            return chapters
                .OrderBy(x => x.Chapter.Number is null)
                .ThenBy(x => x.Chapter.Number)
                .ThenBy(
                    x => Path.GetFileNameWithoutExtension(x.File),
                    StringComparer.OrdinalIgnoreCase);
        }

        async Task ConvertVolumeAsync(VolumeGroup group, string outputDirectoryByManga, CancellationToken cancellationToken)
        {
            var volumeName = $"Volume {group.Volume}";

            var outputPath = Path.Combine(outputDirectoryByManga, $"{volumeName.Sanitize()}.{_Options.OutputExtension}");

            Console.WriteLine($"Creating {Path.GetFileName(outputPath)}");

            await using var outputStream =
                new FileStream(
                    outputPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    64 * 1024,
                    useAsync: true);

            using var outputArchive = new ZipArchive(outputStream, ZipArchiveMode.Create);

            var chapters = OrderChapters(group.Files).ToArray();

            for (var i = 0; i < chapters.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                await AppendArchiveAsync(chapters[i], outputArchive, i + 1, cancellationToken);
            }

            Console.WriteLine($"Saved: {outputPath}");
        }

        async Task AppendArchiveAsync(ChapterFile chapter, ZipArchive outputArchive, int chapterIndex, CancellationToken cancellationToken)
        {
            await using var inputStream =
                new FileStream(
                    chapter.File,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    64 * 1024,
                    useAsync: true);

            using var inputArchive = new ZipArchive(inputStream, ZipArchiveMode.Read);

            var chapterName = Path.GetFileNameWithoutExtension(chapter.File);

            var archiveName = $"{chapterIndex:D4} - {chapterName}".Sanitize();

            foreach (var entry in GetImageEntries(inputArchive))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var outputName = BuildImageName(archiveName, entry.FullName, _Options.ImageLayout);

                await CopyEntryAsync(entry, outputArchive, outputName, cancellationToken);
            }
        }

        static async Task CopyEntryAsync(ZipArchiveEntry source, ZipArchive destination, string outputName, CancellationToken cancellationToken)
        {
            var destinationEntry = destination.CreateEntry(outputName, CompressionLevel.Fastest);

            await using var sourceStream = source.Open();

            await using var destinationStream = destinationEntry.Open();

            await sourceStream.CopyToAsync(destinationStream, 64 * 1024, cancellationToken);
        }

        static IEnumerable<ZipArchiveEntry> GetImageEntries(
            ZipArchive archive)
        {
            return archive.Entries
                .Where(x =>
                    !string.IsNullOrEmpty(x.Name) &&
                    IsImage(x.Name))
                .OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase);
        }

        static string BuildImageName(string archiveName, string originalName, ImageLayout layout)
        {
            var extension = Path.GetExtension(originalName);

            var name = Path.GetFileNameWithoutExtension(originalName);

            return layout switch
            {
                ImageLayout.Flat => $"{archiveName.Sanitize()}_{name.Sanitize()}{extension}",
                ImageLayout.Folder => Path.Combine(archiveName.Sanitize(), $"{name.Sanitize()}{extension}"),
                _ => throw new NotSupportedException($"{layout} is not supported")
            };
        }

        static bool IsArchive(string file)
        {
            var extension = Path.GetExtension(file);

            return extension.Equals(".cbz", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".zip", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsImage(string file)
        {
            var extension = Path.GetExtension(file);

            return extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)
                   || extension.Equals(".avif", StringComparison.OrdinalIgnoreCase);
        }

        static int VolumeComparerKey(string volume)
        {
            return int.TryParse(volume, out var value)
                ? value
                : int.MaxValue;
        }
    }

    // ================================================================
    // CHAPTER NAME PARSER
    // ================================================================

    public static partial class ChapterNameParser
    {
        /*
         * Supported examples:
         *
         * 1-4
         * 2-9
         * 28-186
         *
         * Also:
         *
         * 1 - 4
         * 2 - 9
         * Volume 1 Chapter 4
         * Vol. 2 - Chapter 9
         *
         * Chapter numbers:
         *
         * 52
         * 52,1
         * 52,10
         * 52.10
         */

        public static ParsedChapter Parse(string name)
        {
            var match = VolumeChapterRegex().Match(name);

            if (!match.Success)
                return new ParsedChapter(null, ExtractChapterNumber(name));

            var volume = match.Groups["volume"].Value;
            var chapter = match.Groups["chapter"].Value;

            return new ParsedChapter(
                volume,
                ParseChapterNumber(chapter));
        }

        static ChapterNumber? ExtractChapterNumber(string name)
        {
            var matches = Regex.Matches(
                name,
                @"(?<!\d)(\d+(?:[.,]\d+)?)(?!\d)");

            if (matches.Count == 0)
                return null;

            var value = matches[^1].Groups[1].Value;

            return ParseChapterNumber(value);
        }

        static ChapterNumber ParseChapterNumber(string value)
        {
            var separatorIndex = value.IndexOf(',');

            if (separatorIndex < 0)
                separatorIndex = value.IndexOf('.');

            var mainText = separatorIndex >= 0
                ? value[..separatorIndex]
                : value;

            var partText = separatorIndex >= 0
                ? value[(separatorIndex + 1)..]
                : "0";

            if (!int.TryParse(
                    mainText,
                    System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var main))
            {
                throw new ArgumentException($"Unable to parse string {value} to main part {mainText}");
            }

            if (!int.TryParse(
                    partText,
                    System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var part))
            {
                throw new ArgumentException($"Unable to parse string {value} to partition {partText}");
            }

            return new ChapterNumber(main, part);
        }

        [GeneratedRegex(@"(?<!\d)(?:volume\s*|vol\.?\s*)?(?<volume>\d+)\s*(?:[-–—]\s*(?:chapter\s*)?|\s+chapter\s*)(?<chapter>\d+(?:[.,]\d+)?)(?!\d)", RegexOptions.IgnoreCase)]
        private static partial Regex VolumeChapterRegex();
    }
}
