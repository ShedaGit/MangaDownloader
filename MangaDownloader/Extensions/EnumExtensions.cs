using System.ComponentModel;
using System.Reflection;
using System.Runtime.Serialization;

namespace MangaDownloader.Extensions
{
    public static class EnumExtensions
    {
        public static T Parse<T>(this string value) where T : struct, Enum
        {
            ArgumentNullException.ThrowIfNull(value);

            var result = Enum.Parse<T>(value, true);

            if (false == Enum.IsDefined(result))
                throw new ArgumentException($"Requested value '{value}' was not found in Enum: {typeof(T).Name}.");

            return result;
        }

        public static T Parse<T>(this Enum value) where T : struct, Enum
        {
            ArgumentNullException.ThrowIfNull(value);

            var result = Enum.Parse<T>(value.ToString(), true);

            if (false == Enum.IsDefined(result))
                throw new ArgumentException($"Requested value '{value}' was not found in Enum: {typeof(T).Name}.");

            return result;
        }

        public static T ParseOrDefault<T>(this string? value) where T : struct, Enum
        {
            if (string.IsNullOrWhiteSpace(value))
                return default;

            if (Enum.TryParse<T>(value, out var result) && Enum.IsDefined(result))
                return result;

            return default;
        }

        public static T ParseOrDefault<T>(this string? value, T defaultValue) where T : struct, Enum
        {
            if (string.IsNullOrWhiteSpace(value))
                return defaultValue;

            if (Enum.TryParse<T>(value, true, out var result) && Enum.IsDefined(result))
                return result;

            return defaultValue;
        }

        public static bool TryParse<T>(this string? value, out T result) where T : struct, Enum
        {
            if (Enum.TryParse(value, true, out result) && Enum.IsDefined(result))
                return true;

            result = default;
            return false;
        }

        public static List<T> GetValues<T>(this Enum value)
        {
            var enumValues = new List<T>();

            foreach (FieldInfo fi in value.GetType().GetFields(BindingFlags.Static | BindingFlags.Public))
                enumValues.Add((T)Enum.Parse(value.GetType(), fi.Name, false));

            return enumValues;
        }

        public static List<string> GetNames(this Enum value)
        {
            return [.. value.GetType().GetFields(BindingFlags.Static | BindingFlags.Public).Select(fi => fi.Name)];
        }

        public static List<string> GetDescriptionValues<T>(this Enum value) where T : struct, Enum
        {
            return [.. GetNames(value).Select(obj => GetDescriptionValue(obj.Parse<T>())).Where(v => v is not null).Select(v => v.NotNull())];
        }

        public static string? GetDescriptionValue<T>(this T value) where T : Enum
        {
            if (value == null)
                return null;

            var fieldInfo = value.GetType().GetField(value.ToString());

            if (fieldInfo == null)
                return null;

            if (fieldInfo.GetCustomAttributes(typeof(DescriptionAttribute), false) is not DescriptionAttribute[] descriptionAttributes)
                return null;

            return (descriptionAttributes.Length > 0) ? descriptionAttributes[0].Description : value.ToString();
        }

        public static string? GetStringValue<T>(this T value) where T : Enum
        {
            if (value == null)
                return null;

            var fieldInfo = value.GetType().GetField(value.ToString());

            if (fieldInfo == null)
                return null;

            if (fieldInfo.GetCustomAttributes(typeof(EnumMemberAttribute), false) is not EnumMemberAttribute[] enumAttributes)
                return value.ToString();

            return (enumAttributes.Length > 0) ? enumAttributes[0].Value : value.ToString();
        }

        public static T2? GetAttribute<T, T2>(this T value)
            where T2 : Attribute
            where T : Enum
        {
            if (value == null)
                return null;

            var fieldInfo = value.GetType().GetField(value.ToString());

            if (fieldInfo == null)
                return default;

            if (fieldInfo.GetCustomAttributes(typeof(T2), false) is not T2[] customAttributes)
                return default;

            return (customAttributes.Length > 0) ? customAttributes[0] : default;
        }

        public static IEnumerable<T> GetValues<T>() where T : Enum
        {
            return Enum.GetValues(typeof(T)).Cast<T>();
        }

        public static IEnumerable<T> GetFlags<T>(this T value) where T : Enum
        {
            var valueType = typeof(T);

            if (IsNullable(valueType))
                valueType = Nullable.GetUnderlyingType(valueType);

            return GetFlags(value, [.. Enum.GetValues(valueType.NotNull()).Cast<Enum>()]).Select(e => (T)e);
        }

        public static IEnumerable<T> GetIndividualFlags<T>(this T value) where T : Enum
        {
            var valueType = typeof(T);

            if (IsNullable(valueType))
                valueType = Nullable.GetUnderlyingType(valueType);

            return GetFlags(value, [.. GetFlagValues(valueType.NotNull())]).Select(e => (T)e);
        }

        static IEnumerable<Enum> GetFlags(this Enum value, Enum[] values)
        {
            long bits = Convert.ToInt64(value);
            List<Enum> results = [];

            for (int i = values.Length - 1; i >= 0; i--)
            {
                long mask = Convert.ToInt64(values[i]);
                if (i == 0 && mask == 0L)
                    break;
                if ((bits & mask) == mask)
                {
                    results.Add(values[i]);
                    bits -= mask;
                }
            }

            if (bits != 0L)
                return [];

            if (Convert.ToInt64(value) != 0L)
                return results.Reverse<Enum>();

            if (bits == Convert.ToInt64(value) && values.Length > 0 && Convert.ToInt64(values[0]) == 0L)
                return values.Take(1);

            return [];
        }

        static IEnumerable<Enum> GetFlagValues(Type enumType)
        {
            long flag = 0x1L;

            foreach (var value in Enum.GetValues(enumType).Cast<Enum>())
            {
                long bits = Convert.ToInt64(value);
                if (bits == 0L)
                    continue;

                while (flag < bits) flag <<= 1;

                if (flag == bits)
                    yield return value;
            }
        }

        static bool IsNullable(Type t)
        {
            if (t.IsValueType)
                return IsNullableType(t);

            return true;
        }

        static bool IsNullableType(Type t)
        {
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Nullable<>);
        }
    }
}
