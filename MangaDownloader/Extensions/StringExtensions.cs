using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace MangaDownloader.Extensions
{
    public static class StringExtensions
    {
        public static bool InvariantEquals(this string? value, string? other)
        {
            return string.Equals(value, other, StringComparison.InvariantCultureIgnoreCase);
        }

        public static bool IsNullOrWhiteSpace([NotNullWhen(false)] this string? value)
            => value.NullIfEmptyOfWhiteSpace() is null;

        public static string? NullIfEmptyOfWhiteSpace(this string? value)
        {
            if (value is null)
                return null;

            if (string.IsNullOrWhiteSpace(value))
                return null;
            else
                return value.Trim();
        }

        public static string GetSeriesSlug(this string url)
        {
            var match = Regex.Match(
                url,
                @"\/manga\/([^/?#]+)",
                RegexOptions.IgnoreCase);

            if (!match.Success)
            {
                throw new ArgumentException(
                    $"Could not find manga slug in URL: {url}",
                    nameof(url));
            }

            return match.Groups[1].Value;
        }

        static readonly char[] _InvalidPathChars = Path.GetInvalidFileNameChars();

        public static string SanitizeTitle(this string title) 
            => string.Concat(title.Select(c => _InvalidPathChars.Contains(c) ? '_' : c)).Trim();

        public static string Sanitize(this string value)
        {
            foreach (var character in _InvalidPathChars)
                value = value.Replace(character, '_');

            return value.Trim().TrimEnd('.');
        }
    }
}
