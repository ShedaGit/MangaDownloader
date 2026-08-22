namespace MangaDownloader.Core
{
    public sealed class ConsoleProgress
    {
        private readonly object _lock = new();

        private int _current;

        public void Reset()
        {
            lock (_lock)
            {
                _current = 0;
            }
        }

        public void Report(
            string stage,
            int current,
            int total)
        {
            lock (_lock)
            {
                if (current < _current)
                    return;

                _current = current;

                const int width = 30;

                var progress = total <= 0
                    ? 0
                    : Math.Clamp((double)current / total, 0, 1);

                var completed = (int)(progress * width);

                var bar =
                    new string('█', completed) +
                    new string('░', width - completed);

                Console.Write(
                    $"\r{stage,-15} [{bar}] {current,3}/{total}");

                if (current >= total)
                    Console.WriteLine();
            }
        }
    }
}
