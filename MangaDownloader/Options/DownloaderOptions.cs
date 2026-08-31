using MangaDownloader.Models;

namespace MangaDownloader.Options
{
    public sealed class DownloaderOptions
    {
        public MangaOptions Manga { get; set; } = new();

        public ApiOptions Api { get; set; } = new();

        public DownloadOptions Download { get; set; } = new();

        public ImageOptions Image { get; set; } = new();

        public ArchiveOptions Archive { get; set; } = new();

        public LogOptions Log { get; set; } = new();
    }

    public sealed class MangaOptions
    {
        public List<string> Urls { get; set; } = [];

        public TranslationOptions Branches { get; set; } = new();

        public ChapterSelectionOptions Chapters { get; set; } = new();
    }

    public class TranslationOptions
    {
        public HashSet<int> TranslationBranches { get; set; } = [];

        public HashSet<string> TranslationTeams { get; set; } = [];

        public TranslationMode TranslationMode { get; set; } = TranslationMode.Default;
    }

    public enum TranslationMode
    {
        /// <summary>
        /// Use the first/default translation.
        /// </summary>
        Default,

        /// <summary>
        /// Ask the user to select translations.
        /// </summary>
        Ask,

        /// <summary>
        /// Download every available translation.
        /// </summary>
        All,

        /// <summary>
        /// Download translations specified by branch ID.
        /// </summary>
        Selected
    }

    public sealed class ChapterSelectionOptions
    {
        public bool All { get; set; } = true;

        public string Numbers { get; set; } = "";

        public char[] NumberSeparators { get; set; } = [];

        public int? From { get; set; }

        public int? To { get; set; }
    }

    public sealed class ApiOptions
    {
        public string BaseUrl { get; set; } = "https://api2.mangalib.me/api";//"https://api.cdnlibs.org/api";

        public string ImageServer { get; set; } = "https://img2.imglib.info";

        public string? Token { get; set; }

        public int SiteId { get; set; } = 1;

        public string? TimeZone { get; set; }
    }

    public sealed class DownloadOptions
    {
        public int MaxConcurrency { get; set; } = 4;

        public int Retries { get; set; } = 4;

        public int RequestDelayMilliseconds { get; set; } = 500;
    }

    public sealed class ImageOptions
    {
        public int MaxConcurrency { get; set; } = 3;

        public HashSet<ImageFormat> ConvertFrom { get; set; } = [ImageFormat.Unknown];

        public ImageFormat ConvertTo { get; set; } = ImageFormat.Jpeg;

        public uint Quality { get; set; } = 90;

        public FallbackFormat Fallback { get; set; } = new();
    }

    public sealed class FallbackFormat
    {
        public OnFormatLimit OnLimit { get; set; } = OnFormatLimit.KeepSource;

        public ImageFormat Format { get; set; } = ImageFormat.Jpeg;

        public uint Quality { get; set; } = 90;
    }

    public sealed class ArchiveOptions
    {
        public string OutputDirectory { get; set; } = "Downloads";

        public bool SaveSourceManga { get; set; } = false;

        public string Extension { get; set; } = ".cbz";

        public bool Overwrite { get; set; } = false;

        public bool GroupTranslationsByTeam { get; set; } = false;

        public bool AddTitleToTeamFolder { get; set; } = false;

        public bool AddVolumeNumber { get; set; } = false;
    }

    //TODO
    public sealed class LogOptions
    {
        public bool Enabled { get; set; } = true;

        public string File { get; set; } = "logs/manga-downloader.log";

        public string MinimumLevel { get; set; } = "Information";

        public bool Console { get; set; } = false;
    }
}
