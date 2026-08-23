using MangaDownloader.Extensions;
using MangaDownloader.Models;

namespace MangaDownloader.Sites
{
    public sealed class TranslationSelector
    {
        public static IReadOnlyList<MangaBranch> SelectTeam(IReadOnlyList<MangaBranch> branches)
        {
            if (branches.Count == 1)
                return [branches[0]];

            Console.WriteLine();
            Console.WriteLine("Выберите перевод:");

            for (var i = 0; i < branches.Count; i++)
            {
                var branch = branches[i];

                var teams = string.Join(
                    " | ",
                    branch.Teams.Select(x => x.Name));

                var defaultMark = i == 0
                    ? " [по умолчанию]"
                    : "";

                Console.WriteLine(
                    $"  {i + 1}. {teams}{defaultMark}");
            }

            Console.WriteLine("  A. Все");
            Console.WriteLine();
            Console.Write("Ваш выбор: ");

            var input = Console.ReadLine()?.Trim();

            if (string.IsNullOrEmpty(input) || input == "0")
                return [branches[0]];

            if ("a".InvariantEquals(input) || "all".InvariantEquals(input))
                return branches;

            var indexes = input
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.Parse(x.Trim()) - 1)
                .Distinct()
                .ToArray();

            if (indexes.Any(i => i < 0 || i >= branches.Count))
                throw new ArgumentException("Некорректный номер перевода.");

            return [.. indexes.Select(i => branches[i])];
        }

        public static bool IsUnknownTranslators(string translators) 
            => "Неизвестный".InvariantEquals(translators) || "Unknown".InvariantEquals(translators);
    }
}
