using System.Globalization;
using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Sites
{
    public sealed class ChapterSelector
    {
        readonly ChapterSelectionOptions _Options;

        public ChapterSelector(ChapterSelectionOptions options)
        {
            _Options = options;
        }

        public IReadOnlyList<MangaLibChapter> Select(IReadOnlyList<MangaLibChapter> chapters)
        {
            if (chapters.Count == 0)
                return [];

            if (_Options.All)
                return chapters;

            var selectedNumbers = _Options.Numbers.Split(_Options.NumberSeparators)
                .Select(ParseSafe)
                .Where(x => x.HasValue)
                .Select(x => x.NotNull())
                .ToHashSet();

            var hasRange = _Options.From.HasValue || _Options.To.HasValue;

            if (selectedNumbers.Count == 0 && !hasRange)
                return [];

            if (selectedNumbers.Count > 0)
                Console.WriteLine($"Parsed selected chapters: {string.Join(" | ", selectedNumbers)}");

            var result = new List<MangaLibChapter>();

            foreach (var chapter in chapters)
            {
                if (selectedNumbers.Contains(chapter.Number))
                {
                    result.Add(chapter);
                    continue;
                }

                if (hasRange)
                {
                    if (_Options.From.HasValue &&
                        chapter.Number < _Options.From.Value)
                    {
                        continue;
                    }

                    if (_Options.To.HasValue &&
                        chapter.Number > _Options.To.Value)
                    {
                        continue;
                    }

                    result.Add(chapter);
                }
            }

            return result;
        }

        static double? ParseSafe(string s) 
            => double.TryParse(s,
                               NumberStyles.Float,
                               CultureInfo.InvariantCulture,
                               out var value)
            ? value
            : null;
    }
}
