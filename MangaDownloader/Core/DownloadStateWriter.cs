using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MangaDownloader.Extensions;
using MangaDownloader.Models;

namespace MangaDownloader.Core;

public sealed class DownloadStateWriter : IDisposable
{
    readonly string _StateFilePath;
    readonly string _OutputDirectory;

    readonly FileStream _LockStream;
    readonly DownloadState _State;

    bool _Disposed;

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        }
    };

    public DownloadStateWriter(
        string stateFilePath,
        string outputDirectory)
    {
        _StateFilePath = Path.GetFullPath(stateFilePath);
        _OutputDirectory = Path.GetFullPath(outputDirectory);

        var directory = Path.GetDirectoryName(_StateFilePath);

        if (directory is not null)
            Directory.CreateDirectory(directory);

        _LockStream = new FileStream(
            _StateFilePath,
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.Read);

        _State = Load(_LockStream);
    }

    public List<SimpleMangaState> GetMangaStates() => [.. _State.Mangas.Select(m => new SimpleMangaState(m.Value.Name, m.Value.Slug, m.Value.SpecialValue))];

    public void SetSourceChapters(
        string mangaName,
        IEnumerable<SourceChapter> chapters)
    {
        ThrowIfDisposed();

        var manga = GetOrCreateManga(mangaName);

        var sourceChapters = chapters
            .GroupBy(x => x.Key)
            .Select(x => x.First())
            .OrderBy(x => x.Volume)
            .ThenBy(x => x.Number)
            .ToList();

        manga.SourceChapters = sourceChapters;
        manga.SourceLoaded = true;

        foreach (var chapter in sourceChapters)
        {
            if (string.IsNullOrWhiteSpace(chapter.BranchId) || manga.Branches.Contains(chapter.BranchId))
                continue;


            manga.Branches.Add(chapter.BranchId.TrimEnd('.'));
        }
    }

    public void SetMeta(string mangaName, MangaLibMeta meta)
    {
        ThrowIfDisposed();

        var manga = GetOrCreateManga(mangaName);

        manga.Slug = meta.Slug;
        manga.CompletionStatus.ReleaseStatus = meta.ReleaseStatus;
        manga.CompletionStatus.TranslationStatus = meta.TranslationStatus;
        manga.Summary = meta.Summary;
        manga.Genres = [.. meta.Genres];
        manga.Tags = [.. meta.Tags];
    }

    public void SetSpecialValue(string mangaName, string specialValue)
    {
        ThrowIfDisposed();

        var manga = GetOrCreateManga(mangaName);

        manga.SpecialValue = specialValue;
    }

    public void MarkDownloaded(
        string mangaName,
        double volume,
        double number,
        string? numberRaw,
        string? branchId)
    {
        ThrowIfDisposed();

        var manga = GetOrCreateManga(mangaName);

        var chapter = new DownloadedChapter
        {
            Volume = volume,
            Number = number,
            NumberRaw = numberRaw,
            BranchId = branchId,
        };

        var existing = manga.DownloadedChapters
            .FirstOrDefault(x => x.Key == chapter.Key);

        if (existing is null)
            manga.DownloadedChapters.Add(chapter);

        manga.DownloadedChapters = [.. manga.DownloadedChapters.OrderBy(x => x.Volume).ThenBy(x => x.Number)];
    }

    public void ScanDownloadedFiles(
        string mangaName)
    {
        ThrowIfDisposed();

        var mangaDirectory = Path.Combine(
            _OutputDirectory,
            mangaName);

        if (!Directory.Exists(mangaDirectory))
            return;

        var manga = GetOrCreateManga(mangaName);

        foreach (var file in Directory.EnumerateFiles(
                     mangaDirectory,
                     "*.cbz",
                     SearchOption.AllDirectories))
        {
            if (IsUnderSourceDirectory(file))
                continue;

            if (!TryParseChapterFile(file, out var chapter))
                continue;

            ArgumentNullException.ThrowIfNull(chapter);

            string? branchId = null;

            if (!string.IsNullOrWhiteSpace(chapter.Translator) && manga.Branches.Contains(chapter.Translator))
                branchId = chapter.Translator;

            MarkDownloaded(
                mangaName,
                chapter.Volume,
                chapter.Number,
                chapter.NumberRaw,
                branchId);
        }
    }

    public void RebuildStatuses()
    {
        ThrowIfDisposed();

        foreach (var manga in _State.Mangas.Values)
            manga.Status = BuildStatus(manga);
    }

    public void Save()
    {
        ThrowIfDisposed();

        RebuildStatuses();

        _State.UpdatedAtUtc = DateTimeOffset.UtcNow;

        _LockStream.Position = 0;
        _LockStream.SetLength(0);

        JsonSerializer.Serialize(
            _LockStream,
            _State,
            JsonOptions);

        _LockStream.Flush(true);
    }

    public void Dispose()
    {
        if (_Disposed)
            return;

        try
        {
            Save();
        }
        finally
        {
            _LockStream.Dispose();
            _Disposed = true;
        }
    }

    MangaState GetOrCreateManga(string name)
    {
        var id = CreateStableGuid(name);

        if (_State.Mangas.TryGetValue(id, out var manga))
            return manga;

        manga = new MangaState
        {
            Id = id,
            Name = name
        };

        _State.Mangas[id] = manga;

        return manga;
    }

    static DownloadState Load(FileStream stream)
    {
        if (stream.Length == 0)
            return new DownloadState();

        stream.Position = 0;

        try
        {
            var state = JsonSerializer.Deserialize<DownloadState>(
                stream,
                JsonOptions);

            return state ?? new DownloadState();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "The download state file contains invalid JSON.");
        }
    }

    MangaDownloadedStatus BuildStatus(MangaState manga)
    {
        if (!manga.SourceLoaded)
            return manga.Status;

        var downloaded = manga.DownloadedChapters
            .Select(x => x.Key)
            .ToHashSet();

        var source = manga.SourceChapters
            .ToDictionary(x => x.Key);

        var downloadedKeys = downloaded
            .OrderBy(x => x.Volume)
            .ThenBy(x => x.Number)
            .ToList();

        var missingInSource = downloadedKeys
            .Where(x => !source.ContainsKey(x))
            .ToList();

        var missing = source.Values
            .Where(x => x.IsOpen)
            .Where(x => !downloaded.Contains(x.Key))
            .Select(x => x.Key)
            .OrderBy(x => x.Volume)
            .ThenBy(x => x.Number)
            .ToList();

        var closed = source.Values
            .Where(x => !x.IsOpen)
            .Where(x => !downloaded.Contains(x.Key))
            .Select(x => x.Key)
            .OrderBy(x => x.Volume)
            .ThenBy(x => x.Number)
            .ToList();

        return new MangaDownloadedStatus
        {
            /*
             * ВАЖНО:
             *
             * Здесь используем ВСЕ downloadedKeys,
             * а не только присутствующие в source.
             *
             * Поэтому MissingInSource всё равно считается
             * скачанной главой.
             */
            Downloaded = FormatRanges(downloadedKeys),

            Missing = FormatRanges(missing),

            Closed = FormatRanges(closed),

            MissingInSource = FormatRanges(missingInSource)
        };
    }

    bool IsUnderSourceDirectory(string file)
    {
        var sourceDirectory = Path.GetFullPath(
            Path.Combine(_OutputDirectory, "Source"));

        var fullFile = Path.GetFullPath(file);

        return fullFile.StartsWith(
            sourceDirectory + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
    }

    static bool TryParseChapterFile(
        string filePath,
        out ParsedChapter? chapter)
    {
        chapter = default;

        var fileName = Path.GetFileNameWithoutExtension(filePath);

        /*
         * Сначала разбираем только начало:
         *
         * 1-2
         * 1-2 Название
         * 1-2 - Название
         * 1-2 - Название (Nippa)
         * 28-182 - Final Chapter (Japit Comics)
         */
        var match = Regex.Match(
            fileName,
            @"^(?<volume>\d+(?:[.,]\d+)?)\s*-\s*(?<number>\d+(?:[.,]\d+)?)(?<rest>.*)$",
            RegexOptions.CultureInvariant);

        if (!match.Success)
            return false;

        if (!TryParseNumber(match.Groups["volume"].Value, out var volume) ||
            !TryParseNumber(match.Groups["number"].Value, out var number))
        {
            return false;
        }

        var numberRaw = match.Groups["number"].Value.Replace(',', '.');

        var rest = match.Groups["rest"].Value.Trim();

        string? translator = null;

        /*
         * Переводчик считается только если он находится
         * в самых последних круглых скобках.
         *
         * Например:
         *
         * 1-2 - Название (Nippa)
         *                  ^^^^^
         *
         * 1-2 - Название (Japit Comics)
         *                  ^^^^^^^^^^^^^
         */
        if (rest.Length > 0)
        {
            var translatorMatch = Regex.Match(
                rest,
                @"\((?<translator>[^()]*)\)\s*$",
                RegexOptions.CultureInvariant);

            if (translatorMatch.Success)
            {
                translator = translatorMatch
                    .Groups["translator"]
                    .Value
                    .NullIfEmptyOfWhiteSpace();
            }
            else if (TryExtractTranslator(rest, out var extractedTranslators))
            {
                translator = extractedTranslators.NullIfEmptyOfWhiteSpace();
            }
        }

        chapter = new ParsedChapter(
            volume,
            number,
            numberRaw,
            translator);

        return true;
    }

    static bool TryExtractTranslator(string rest, [NotNullWhen(true)] out string? result)
    {
        var end = rest.TrimEnd();

        result = null;

        if (!end.EndsWith(')'))
            return false;

        var depth = 0;

        for (var i = end.Length - 1; i >= 0; i--)
        {
            switch (end[i])
            {
                case ')':
                    depth++;
                    break;

                case '(':
                    depth--;

                    if (depth == 0)
                    {
                        result = end[(i + 1)..^1].Trim();
                        return true;
                    }

                    break;
            }
        }

        return false;
    }

    static bool TryParseNumber(string value, out double number)
    {
        return double.TryParse(
            value.Replace(',', '.'),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out number);
    }

    static string FormatRanges(
        IEnumerable<ChapterKey> chapters)
    {
        var ordered = chapters
            .Select(x => (x.Volume, x.Number))
            .Distinct()
            .OrderBy(x => x.Volume)
            .ThenBy(x => x.Number)
            .ToList();

        if (ordered.Count == 0)
            return string.Empty;

        var ranges = new List<string>();

        var start = ordered[0];
        var previous = ordered[0];

        for (var i = 1; i < ordered.Count; i++)
        {
            var current = ordered[i];

            if (current.Volume == previous.Volume &&
                IsNextChapter(previous.Number, current.Number))
            {
                previous = current;
                continue;
            }

            ranges.Add(FormatRange(start, previous));

            start = current;
            previous = current;
        }

        ranges.Add(FormatRange(start, previous));

        return string.Join(", ", ranges);
    }

    static bool IsNextChapter(
        double previous,
        double current)
    {
        const double epsilon = 0.000001;

        if (Math.Abs(current - previous - 1) < epsilon)
            return true;

        var previousWhole = Math.Truncate(previous);
        var currentWhole = Math.Truncate(current);

        var previousFraction = previous - previousWhole;
        var currentFraction = current - currentWhole;

        if (Math.Abs(previousWhole - currentWhole) < epsilon &&
            previousFraction < epsilon &&
            currentFraction > epsilon)
        {
            return true;
        }

        if (Math.Abs(previousWhole - currentWhole) < epsilon &&
            previousFraction > epsilon &&
            currentFraction > previousFraction)
        {
            return true;
        }

        if (Math.Abs(currentWhole - previousWhole - 1) < epsilon &&
            previousFraction > epsilon &&
            currentFraction < epsilon)
        {
            return true;
        }

        return false;
    }

    static string FormatRange(
    (double Volume, double Number) start,
    (double Volume, double Number) end)
    {
        if (start == end)
            return FormatChapter(start);

        return $"{FormatChapter(start)} - {FormatChapter(end)}";
    }

    static string FormatChapter((double Volume, double Number) chapter)
        => $"{FormatNumber(chapter.Volume)}-{FormatNumber(chapter.Number)}";

    static string FormatNumber(double value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);

    static Guid CreateStableGuid(string mangaName)
    {
        var normalized = mangaName
            .Trim()
            .ToUpperInvariant();

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(normalized));

        Span<byte> bytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(bytes);

        return new Guid(bytes);
    }

    void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(
            _Disposed,
            this);
    }

    sealed record ParsedChapter(
        double Volume,
        double Number,
        string NumberRaw,
        string? Translator);
}
