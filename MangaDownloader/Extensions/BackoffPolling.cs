namespace MangaDownloader.Extensions
{
    public class BackOffPolling
    {
        public static async Task<T> PollAsync<T>(
            Func<Task<T>> action,
            Func<T, bool> isCompleted,
            int maxAttempts = 10,
            TimeSpan? initialDelay = null,
            TimeSpan? maxDelay = null,
            CancellationToken cancellationToken = default)
        {
            var delay = initialDelay ?? TimeSpan.FromSeconds(1);
            var max = maxDelay ?? TimeSpan.FromSeconds(30);

            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    var result = await action();

                    if (isCompleted(result))
                        return result;

                    if (attempt < maxAttempts)
                    {
                        Console.WriteLine(
                            $"Attempt {attempt}/{maxAttempts} was not successful. " +
                            $"Retrying in {delay.TotalSeconds:0.#}s...");
                    }
                }
                catch (Exception ex) when (attempt < maxAttempts)
                {
                    if (ex.Message.Contains("404 (Not Found)"))
                        throw;

                    Console.WriteLine(
                        $"Attempt {attempt}/{maxAttempts} failed: {ex.Message}. " +
                        $"Retrying in {delay.TotalSeconds:0.#}s...");
                }

                if (attempt == maxAttempts)
                    break;

                await Task.Delay(delay, cancellationToken);

                delay = TimeSpan.FromMilliseconds(
                    Math.Min(delay.TotalMilliseconds * 2, max.TotalMilliseconds));
            }

            throw new TimeoutException($"Polling failed after {maxAttempts} attempts.");
        }
    }
}