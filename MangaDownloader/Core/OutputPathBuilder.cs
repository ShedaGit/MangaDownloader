using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Core
{
    public sealed class OutputPathBuilder
    {
        readonly ArchiveOptions _Options;

        public OutputPathBuilder(ArchiveOptions options)
        {
            _Options = options;
        }

        public string BuildChapterPath(MangaLibChapterContent content)
        {
            var mangaDirectory = Path.Combine(_Options.OutputDirectory, Sanitize(content.Title));

            var chapterNumber = content.Number.ToString("0.###");

            var filename = chapterNumber;

            if (!string.IsNullOrWhiteSpace(content.Name))
                filename += $" - {content.Name}";

            if (!string.IsNullOrWhiteSpace(content.Translators))
                filename += $" ({content.Translators})";

            filename += $".{_Options.Extension}";

            return Path.Combine(mangaDirectory, Sanitize(filename));
        }

        static string Sanitize(string value)
        {
            foreach (var character in Path.GetInvalidFileNameChars())
                value = value.Replace(character, '_');

            return value.Trim();
        }
    }
}
