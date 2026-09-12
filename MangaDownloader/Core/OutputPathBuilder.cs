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
            var mangaDirectory = Path.Combine(_Options.OutputDirectory, content.Title.Sanitize());

            var fileName = BuildChapterFileName(content);

            return Path.Combine(mangaDirectory, fileName);
        }

        public string BuildSourceChapterPath(MangaLibChapterContent content)
        {
            var mangaDirectory = Path.Combine(_Options.OutputDirectory, "Source", content.Title.Sanitize());

            var fileName = BuildChapterFileName(content);

            return Path.Combine(mangaDirectory, fileName);
        }

        string BuildChapterFileName(MangaLibChapterContent content)
        {
            string? volume = null;

            if (_Options.AddVolumeNumber && !string.IsNullOrWhiteSpace(content.Volume))
                volume = $"{content.Volume.Sanitize()}-";

            var chapter = content.NumberRaw.Replace('.', ',').Trim();

            var title = string.IsNullOrWhiteSpace(content.Name)
                ? null
                : $" - {content.Name.Sanitize()}";

            var translators = string.IsNullOrWhiteSpace(content.Translators)
                ? null
                : $" ({content.Translators.Sanitize()})";

            var fileName = $"{volume}{chapter}{title}{translators}.{_Options.Extension}";

            if (_Options.GroupTranslationsByTeam && translators is not null)
            {
                if (_Options.AddTitleToTeamFolder)
                    fileName = Path.Combine($"{content.Title.Sanitize()} ({content.Translators.NotNull().Sanitize()})", fileName);
                else
                    fileName = Path.Combine(content.Translators.NotNull().Sanitize(), fileName);
            }

            return fileName;
        }
    }
}
