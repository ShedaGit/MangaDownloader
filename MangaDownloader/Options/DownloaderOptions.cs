using MangaDownloader.Models;

namespace MangaDownloader.Options
{
    public sealed class DownloaderOptions
    {
        public BasePipeline Pipeline { get; set; }

        public string StateFilePath { get; set; } = "download-state.json";

        public MangaOptions Manga { get; set; } = new();

        public ApiOptions Api { get; set; } = new();

        public DownloadOptions Download { get; set; } = new();

        public ImageOptions Image { get; set; } = new();

        public ArchiveOptions Archive { get; set; } = new();

        public ArchiveConverterOptions ArchiveConverter { get; set; } = new();

        public LogOptions Log { get; set; } = new();

        public DownloadState State { get; set; } = null!;
    }

    public enum BasePipeline
    {
        Download,
        DownloadV2,
        DownloadZazaza,
        DownloadMissing,
        ArchiveConversion,
        ImageConversion,
        UpdateState,
        UpdateStateByUrl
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
        public Endpoint BaseEndpoint { get; set; } = new();

        public Dictionary<string, Endpoint> ExtraEndpoints { get; set; } = new Dictionary<string, Endpoint>(StringComparer.InvariantCultureIgnoreCase);
    }

    public sealed class Endpoint
    {
        public string ServerUrl { get; set; } = "https://api2.mangalib.me/api";

        public string ImageServer { get; set; } = "https://img2.imglib.info";

        public string? ImageFallbackServer { get; set; } = "https://img3.cdnlibs.org";

        public string Token { get; set; } = "";

        public string Referer { get; set; } = "https://mangalib.me/";

        public int SiteId { get; set; } = 1;
    }

    public sealed class DownloadOptions
    {
        public int PageRateLimit { get; set; } = 9;

        public int MaxConcurrency { get; set; } = 4;

        public int PageDownloadRetries { get; set; } = 4;

        public int RequestInitialTimeoutSeconds { get; set; } = 1;

        public int RequestMaxTimeoutSeconds { get; set; } = 10;

        public int RequestRetries { get; set; } = 20;

        public int DelayMilliseconds { get; set; } = 1500;

        public bool EnableJitterDelay { get; set; } = true;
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

    public sealed class ArchiveConverterOptions
    {
        public string InputDirectory { get; set; } = "Downloads\\Archive\\in";

        public string OutputDirectory { get; set; } = "Downloads\\Archive\\out";

        public ArchiveSplitMode SplitMode { get; set; } =
            ArchiveSplitMode.ByVolume;

        public VolumeMode VolumeMode { get; set; } =
            VolumeMode.ByName;

        public ImageLayout ImageLayout { get; set; } =
            ImageLayout.Folder;

        /// <summary>
        /// Used when VolumeMode == ByChapterCount.
        ///
        /// Example:
        /// 10 means every 10 chapters become a volume.
        /// </summary>
        public int ChaptersPerVolume { get; set; } = 10;

        /// <summary>
        /// Maximum number of output archives being created simultaneously.
        /// Has effect when SplitMode == ByVolume.
        /// </summary>
        public int MaxConcurrency { get; set; } = 2;

        public string OutputExtension { get; set; } = "cbz";
    }

    public enum ArchiveSplitMode
    {
        ByVolume,
        ByArchive
    }

    public enum VolumeMode
    {
        ByName,
        ByChapterCount
    }

    public enum ImageLayout
    {
        Folder,
        Flat
    }
}
