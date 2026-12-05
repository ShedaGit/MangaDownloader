using MangaDownloader.Extensions;
using MangaDownloader.Options;
using Microsoft.Extensions.Configuration;

namespace MangaDownloader
{
    internal class ConfigurationLoader
    {
        public static DownloaderOptions Load(string[] args)
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile(
                    "appsettings.json",
                    optional: false,
                    reloadOnChange: false)
                .AddJsonFile(
                    "appsettings.local.json",
                    optional: true,
                    reloadOnChange: false)
                .AddEnvironmentVariables("MANGA_")
                .AddCommandLine(args)
                .Build();

            var options = configuration.Get<DownloaderOptions>() 
                    ?? throw new InvalidOperationException("Failed to load application configuration");

            Validate(options);
            Normalize(options);

            return options;
        }

        static void Validate(DownloaderOptions options)
        {
            if (options.Pipeline == BasePipeline.ArchiveConversion)
            {
                if (options.ArchiveConverter.MaxConcurrency <= 0)
                    throw new InvalidOperationException($"{nameof(options.ArchiveConverter.MaxConcurrency)} cannot be negative");

                if (options.ArchiveConverter.VolumeMode == VolumeMode.ByChapterCount && options.ArchiveConverter.ChaptersPerVolume <= 0)
                    throw new InvalidOperationException($"{nameof(options.ArchiveConverter.ChaptersPerVolume)} cannot be negative");

                if (options.ArchiveConverter.InputDirectory.IsNullOrWhiteSpace())
                    throw new InvalidOperationException($"{nameof(options.ArchiveConverter.InputDirectory)} cannot be empty.");

                if (false == Directory.Exists(options.ArchiveConverter.InputDirectory))
                    throw new InvalidOperationException($"{nameof(options.ArchiveConverter.InputDirectory)} folder does not exists.");

                if (options.ArchiveConverter.OutputExtension.IsNullOrWhiteSpace())
                    throw new InvalidOperationException($"{nameof(options.ArchiveConverter.OutputExtension)} cannot be empty.");
                return;
            }

            if (options.Pipeline == BasePipeline.Download && options.Manga.Urls.Count == 0)
                throw new InvalidOperationException("No manga URLs configured");

            if (options.Download.MaxConcurrency <= 0)
                throw new InvalidOperationException($"{nameof(options.Download.MaxConcurrency)} cannot be negative");

            if (options.Image.MaxConcurrency <= 0)
                throw new InvalidOperationException($"{nameof(options.Download.MaxConcurrency)} cannot be negative");

            if (options.Download.PageDownloadRetries < 0)
                throw new InvalidOperationException($"{nameof(options.Download.PageDownloadRetries)} cannot be negative");

            if (options.Image.Quality is < 1 or > 100)
                throw new InvalidOperationException($"{nameof(options.Image.Quality)} must be between 1 and 100");

            if (options.Manga.Chapters.From.HasValue && options.Manga.Chapters.To.HasValue && options.Manga.Chapters.To < options.Manga.Chapters.From)
                throw new InvalidOperationException($"{nameof(options.Manga.Chapters.To)} cannot be less than {nameof(options.Manga.Chapters.From)} in chapter selection.");
        }

        static void Normalize(DownloaderOptions options)
        {
            if (options.Manga.Chapters.NumberSeparators.Length == 0)
                options.Manga.Chapters.NumberSeparators = [',', ';', ' '];

            if (options.Archive.Extension.StartsWith('.'))
                options.Archive.Extension = options.Archive.Extension.TrimStart('.');

            if (options.ArchiveConverter.OutputExtension.StartsWith('.'))
                options.ArchiveConverter.OutputExtension = options.ArchiveConverter.OutputExtension.TrimStart('.');
        }
    }
}
