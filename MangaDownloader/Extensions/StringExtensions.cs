namespace MangaDownloader.Extensions
{
    public static class StringExtensions
    {
        public static bool InvariantEquals(this string? value, string? other)
        {
            return string.Equals(value, other, StringComparison.InvariantCultureIgnoreCase);
        }
    }
}
