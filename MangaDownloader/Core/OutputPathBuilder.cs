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
            var translators = content.Translators is null
                ? null
                : $" ({content.Translators})";

            var filename = $"{content.Title} - {content.Number:0.###}{translators}.{_Options.Extension}";

            return Path.Combine(
                _Options.OutputDirectory,
                filename);
        }
    }
}
