using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MangaDownloader.Models
{
    public sealed class MangaLibChapter
    {
        public double Number { get; init; }

        // Важно: не теряем оригинальное значение.
        public string NumberRaw { get; init; } = "";

        public string Volume { get; init; } = "";

        public string? Title { get; init; }

        public string Language { get; init; } = "";
    }

    public sealed class MangaLibChapterContent
    {
        public string? Title { get; init; }

        public double Number { get; init; }

        public string Language { get; init; } = "";

        public IReadOnlyList<MangaLibPage> Pages { get; init; } =
            Array.Empty<MangaLibPage>();
    }

    public sealed class MangaLibPage
    {
        public int Number { get; init; }

        public string Url { get; init; } = "";
    }
}
