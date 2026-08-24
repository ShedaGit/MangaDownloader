using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace MangaDownloader.Extensions
{
    public static class ThrowExtensions
    {
        [DebuggerStepThrough]
        public static void ThrowIfNull([NotNull] this object? value, string? message = null, [CallerArgumentExpression(nameof(value))] string? parameterName = null)
            => _ = value ?? throw new ArgumentNullException(parameterName, message);

        [return: NotNull]
        [DebuggerStepThrough]
        public static T NotNull<T>([NotNull] this T? property, [CallerArgumentExpression(nameof(property))] string? parameterName = null) where T : class
            => property ?? throw new NullReferenceException($"Property '{parameterName}' value was null.");

        [return: NotNull]
        [DebuggerStepThrough]
        public static T NotNull<T>([NotNull] this T? property, [CallerArgumentExpression(nameof(property))] string? parameterName = null) where T : struct
        {
            if (property.HasValue == false)
            {
                throw new NullReferenceException($"Property {parameterName} value was null.");
            }

            return (T)property;
        }
    }
}
