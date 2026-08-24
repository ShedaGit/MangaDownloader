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

            var options = configuration.Get<DownloaderOptions>();

            if (options is null)
                throw new InvalidOperationException(
                    "Failed to load application configuration.");

            Validate(options);
            Normalize(options);

            return options;
        }

        static void Validate(DownloaderOptions options)
        {
            if (options.Manga.Urls.Count == 0)
                throw new InvalidOperationException(
                    "No manga URLs configured.");

            if (options.Download.MaxConcurrency <= 0)
                throw new InvalidOperationException(
                    "Download.MaxConcurrency must be greater than zero.");

            if (options.Image.MaxConcurrency <= 0)
                throw new InvalidOperationException(
                    "Image.MaxConcurrency must be greater than zero.");

            if (options.Download.Retries < 0)
                throw new InvalidOperationException(
                    "Download.Retries cannot be negative.");

            if (options.Image.JpegQuality is < 1 or > 100)
                throw new InvalidOperationException(
                    "Image.JpegQuality must be between 1 and 100.");
        }

        static void Normalize(DownloaderOptions options)
        {
            if (options.Manga.Chapters.NumberSeparators.Length == 0)
                options.Manga.Chapters.NumberSeparators = [',', ';', ' '];

            if (options.Archive.Extension.StartsWith('.'))
                options.Archive.Extension = options.Archive.Extension[1..];
        }
    }
}
