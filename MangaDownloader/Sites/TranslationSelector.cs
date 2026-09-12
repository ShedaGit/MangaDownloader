using MangaDownloader.Extensions;
using MangaDownloader.Models;
using MangaDownloader.Options;

namespace MangaDownloader.Sites
{
    public sealed class TranslationSelector
    {
        readonly TranslationOptions _Options;

        public TranslationSelector(TranslationOptions options)
        {
            _Options = options;
        }

        public IReadOnlyList<MangaBranch> SelectBranches(IReadOnlyList<MangaBranch> branches)
        {
            if (branches.Count == 1 && _Options.TranslationMode == TranslationMode.Ask)
                return [branches[0]];

            var result = _Options.TranslationMode switch
            {
                TranslationMode.Default => [branches[0]],
                TranslationMode.Ask => AskUser(branches),
                TranslationMode.All => branches,
                TranslationMode.Selected => [.. 
                    branches.Where(b => (b.BranchId is not null && _Options.TranslationBranches.Contains(b.BranchId.NotNull()))
                        || b.Teams.Any(t => _Options.TranslationTeams.Contains(t.Name, StringComparer.InvariantCultureIgnoreCase)))
                    ],
                _ => throw new NotSupportedException($"Mode {_Options.TranslationMode} is not supported.")
            };

            return result;
        }

        public IReadOnlyList<MangaBranch> SelectTeam(IReadOnlyList<MangaBranch> branches)
        {
            if (branches.Count == 1)
                return [branches[0]];

            return AskUser(branches);
        }

        IReadOnlyList<MangaBranch> AskUser(IReadOnlyList<MangaBranch> branches)
        {
            Console.WriteLine();
            Console.WriteLine("Select translation team:");

            for (var i = 0; i < branches.Count; i++)
            {
                var branch = branches[i];

                var teams = string.Join(
                    " | ",
                    branch.Teams.Select(x => x.Name));

                var defaultMark = i == 0
                    ? " [default]"
                    : "";

                Console.WriteLine(
                    $"  {i + 1}. {teams}{defaultMark}");
            }

            Console.WriteLine("  A. All");
            Console.WriteLine("  999. None");
            Console.WriteLine();
            Console.Write("Your choice: ");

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

            if (indexes.Any(i => i == 998))
                return [];

            if (indexes.Any(i => i < 0 || i >= branches.Count))
                throw new ArgumentException("Incorrect team numbers.");

            return [.. indexes.Select(i => branches[i])];
        }

        public static bool IsUnknownTranslators(string translators) 
            => "Неизвестный".InvariantEquals(translators) || "Unknown".InvariantEquals(translators) || string.IsNullOrWhiteSpace(translators);

        public static string? GetTranslators(MangaBranch branch)
        {
            var translators = string.Join(" & ", branch.Teams.Select(team => Sanitize(team.Name)));

            if (IsUnknownTranslators(translators))
                translators = null;

            return translators;
        }

        static string Sanitize(string title)
        {
            var invalidChars = Path.GetInvalidFileNameChars();

            return string.Concat(
                    title.Select(c =>
                        invalidChars.Contains(c) ? '_' : c))
                .Trim().TrimEnd('.');
        }
    }
}
