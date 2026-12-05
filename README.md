# MangaDownloader

MangaDownloader is a .NET console application that downloads MangaLib chapters as CBZ files. It can select chapters and translation teams, convert page images with Magick.NET, keep a JSON catalog of downloaded chapters, and reorganize existing archives by chapter or volume.

## Quick start

Use a .NET SDK capable of building `net8.0` and the .NET 8 runtime to run the application. From the repository root, run these commands in PowerShell. Replace `YOUR-SERIES-SLUG` with the slug from a MangaLib series URL.

```powershell
dotnet build MangaDownloader.sln
dotnet run --project MangaDownloader -- --Pipeline=Download "--Manga:Urls:0=https://mangalib.me/ru/manga/YOUR-SERIES-SLUG" "--Api:BaseEndpoint:Token="
```

The checked-in URL list is empty. The empty token override runs without authentication. If the endpoint requires authentication, supply the raw bearer token through [appsettings.json](MangaDownloader/appsettings.json) or command args. Command-line arguments take precedence over environment variables.

With the supplied settings, chapter archives go under `Manga`, and the catalog is `state.json`. Relative output and state paths resolve against the application's working directory. Use absolute paths when running from a scheduler or when the destination matters. Press Ctrl+C to request cancellation. After an interruption during archive writing, check the last CBZ for missing pages before resuming, since the downloader can skip an existing file.

## Workflows

| Pipeline | Purpose |
| --- | --- |
| `Download` | Download selected chapters and translations for the configured series URLs. |
| `DownloadMissing` | Revisit series already in the state catalog and download chapters the downloader considers missing. |
| `UpdateStateByUrl` | Refresh the catalog for the configured URLs. |
| `UpdateState` | Refresh entries already in the catalog. |
| `ArchiveConversion` | Read existing archives from `ArchiveConverter:InputDirectory` and write reorganized archives under `ArchiveConverter:OutputDirectory`. |

To refresh the catalog for a series without downloading its pages, use the quick-start command with `--Pipeline=UpdateStateByUrl`. To reorganize local archives, use a separate output directory:

```powershell
dotnet run --project MangaDownloader -- --Pipeline=ArchiveConversion "--ArchiveConverter:InputDirectory=C:/Manga/Input" "--ArchiveConverter:OutputDirectory=C:/Manga/Output"
```

Zazaza is an experimental downloader implementation. Its CLI entry is disabled, and using it requires code-level integration. Standalone `ImageConversion` is also unimplemented. Page conversion during a MangaLib download is available through the `Image` settings.

## Configuration

The application loads [appsettings.json](MangaDownloader/appsettings.json) from the executable directory, and command-line arguments, in that order. For nested keys, use double underscores in environment variables and colons in command-line arguments.

| Setting | Use |
| --- | --- |
| `Manga:Urls` | Series URLs. The downloader recognizes the hosts `mangalib.me`, `hentailib.me`, and `v2.shlib.life`. Alternate hosts use their own configured endpoints. |
| `Manga:Chapters` and `Manga:Branches` | Select chapters by number or range and choose translations. Set `Manga:Chapters:All` to `false` to apply a chapter filter. |
| `Download:MaxConcurrency` and `Image:MaxConcurrency` | Limit concurrent page downloads and image conversions independently. |
| `Archive:OutputDirectory` and `Archive:SaveSourceManga` | Choose the archive destination and optionally save original page images in a separate source archive. |
| `StateFilePath` | Choose the JSON catalog location. If using a nested path, create its parent directory first. |

Keep real tokens and cookies out of tracked files. The project copies a local JSON override into the build output when present, so check the contents before sharing a build.

## License

[Apache License 2.0](LICENSE.txt)
