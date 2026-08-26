using MangaDownloader.Extensions;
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

            var fileName = BuildChapterFileName(content);

            return Path.Combine(mangaDirectory, fileName);
        }

        public string BuildSourceChapterPath(MangaLibChapterContent content)
        {
            var mangaDirectory = Path.Combine(_Options.OutputDirectory, "Source", Sanitize(content.Title));

            var fileName = BuildChapterFileName(content);

            return Path.Combine(mangaDirectory, fileName);
        }

        string BuildChapterFileName(MangaLibChapterContent content)
        {
            var chapter = content.Number.ToString("0.###");

            var title = string.IsNullOrWhiteSpace(content.Name)
                ? null
                : $" - {Sanitize(content.Name)}";

            var translators = string.IsNullOrWhiteSpace(content.Translators)
                ? null
                : $" ({Sanitize(content.Translators)})";

            var fileName = $"{chapter}{title}{translators}.{_Options.Extension}";

            if (_Options.GroupTranslationsByTeam && translators is not null)
                fileName = Path.Combine(Sanitize(content.Translators.NotNull()), fileName);

            return fileName;
        }

        static string Sanitize(string value)
        {
            foreach (var character in Path.GetInvalidFileNameChars())
                value = value.Replace(character, '_');

            return value.Trim();
        }
    }
}
