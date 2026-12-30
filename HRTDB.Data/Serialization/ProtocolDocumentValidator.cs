using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

using HRTDB.Data.Enums;

namespace HRTDB.Data.Serialization;

internal static class ProtocolDocumentValidator
{
    private static readonly NullabilityInfoContext Nullability = new();
    private static readonly Regex DateTimeOffsetPattern = new(
        "^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\\.[0-9]{1,7})?(Z|[+-][0-9]{2}:[0-9]{2})$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly JsonSerializerSettings Settings = new()
    {
        ContractResolver = new DefaultContractResolver(),
    };

    public static T Deserialize<T>(JToken token, DataFormat format)
    {
        Validate(token, typeof(T), "$", null, format);
        return ProtocolDocumentCodec.Deserialize<T>(token, format);
    }

    private static void Validate(JToken token, Type type, string path, PropertyInfo? property, DataFormat format)
    {
        var nullableType = Nullable.GetUnderlyingType(type);
        var effectiveType = nullableType ?? type;
        if (token.Type == JTokenType.Null)
        {
            if (nullableType is not null || IsNullableReference(property))
            {
                return;
            }

            Reject(path, "null is not allowed");
        }

        if (effectiveType == typeof(string))
        {
            RequireToken(token, JTokenType.String, path);
            return;
        }

        if (effectiveType == typeof(HRTDB.Domain.Models.GeneralVersion))
        {
            ValidateGeneralVersion(token, path);
            return;
        }

        if (effectiveType == typeof(Guid))
        {
            RequireString(token, path, value => Guid.TryParseExact(value, "D", out _));
            return;
        }

        if (effectiveType == typeof(DateOnly))
        {
            RequireString(token, path, value => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _));
            return;
        }

        if (effectiveType == typeof(TimeSpan))
        {
            RequireString(token, path, value => TimeSpan.TryParseExact(value, "c", CultureInfo.InvariantCulture, out _));
            return;
        }

        if (effectiveType == typeof(TimeOnly))
        {
            RequireString(token, path, value => TimeOnly.TryParseExact(value, "HH:mm:ss.fffffff", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _));
            return;
        }

        if (effectiveType == typeof(DateTimeOffset))
        {
            RequireString(token, path, IsDateTimeOffset);
            return;
        }

        if (effectiveType == typeof(byte[]))
        {
            if (format is DataFormat.Bson or DataFormat.MessagePack)
            {
                RequireToken(token, JTokenType.Bytes, path);
            }
            else
            {
                RequireString(token, path, IsCanonicalBase64);
            }

            return;
        }

        if (effectiveType.IsEnum)
        {
            RequireString(token, path, value => Enum.GetNames(effectiveType).Contains(value, StringComparer.Ordinal));
            return;
        }

        if (effectiveType == typeof(bool))
        {
            RequireToken(token, JTokenType.Boolean, path);
            return;
        }

        if (effectiveType == typeof(int) || effectiveType == typeof(long))
        {
            RequireInteger(token, effectiveType, path);
            return;
        }

        if (effectiveType == typeof(decimal))
        {
            if (format is DataFormat.Bson or DataFormat.MessagePack)
            {
                RequireString(token, path, IsCanonicalDecimal);
            }
            else
            {
                RequireNumber(token, path);
            }

            return;
        }

        if (effectiveType == typeof(double))
        {
            if (format == DataFormat.MessagePack)
            {
                RequireToken(token, JTokenType.Float, path);
            }
            else
            {
                RequireNumber(token, path);
            }

            var number = token.Value<double>();
            if (double.IsNaN(number) || double.IsInfinity(number))
            {
                Reject(path, "non-finite numbers are not allowed");
            }

            return;
        }

        if (TryGetElementType(effectiveType, out var elementType))
        {
            var arrayToken = token as JArray ?? throw new InvalidDataException($"Invalid data at {path}: an array is required.");

            for (var index = 0; index < arrayToken!.Count; index++)
            {
                Validate(arrayToken[index], elementType, $"{path}[{index}]", null, format);
            }

            return;
        }

        var objectToken = token as JObject ?? throw new InvalidDataException($"Invalid data at {path}: an object is required.");

        var contract = Settings.ContractResolver!.ResolveContract(effectiveType) as JsonObjectContract
            ?? throw new InvalidDataException($"The protocol does not support type {effectiveType.Name}.");
        var properties = contract.Properties
            .Where(item => !item.Ignored && item.PropertyName is not null)
            .ToDictionary(item => item.PropertyName!, StringComparer.Ordinal);
        foreach (var actual in objectToken.Properties())
        {
            if (!properties.ContainsKey(actual.Name))
            {
                Reject(path, "unknown member");
            }
        }

        foreach (var expected in properties.Values)
        {
            var actual = objectToken.Property(expected.PropertyName!, StringComparison.Ordinal);
            var propertyInfo = FindProperty(effectiveType, expected);
            if (actual is null)
            {
                if (!IsNullable(propertyInfo, expected.PropertyType!))
                {
                    Reject($"{path}.{expected.PropertyName}", "required member is missing");
                }

                continue;
            }

            Validate(actual.Value, expected.PropertyType!, $"{path}.{expected.PropertyName}", propertyInfo, format);
        }
    }

    private static PropertyInfo? FindProperty(Type type, JsonProperty property) => type.GetProperty(
        property.UnderlyingName ?? property.PropertyName!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static bool IsNullable(PropertyInfo? property, Type type) => Nullable.GetUnderlyingType(type) is not null
        || IsNullableReference(property);

    private static bool IsNullableReference(PropertyInfo? property) => property is not null
        && Nullability.Create(property).ReadState == NullabilityState.Nullable;

    private static bool TryGetElementType(Type type, out Type elementType)
    {
        if (type == typeof(byte[]))
        {
            elementType = null!;
            return false;
        }

        if (type.IsArray)
        {
            elementType = type.GetElementType()!;
            return true;
        }

        var enumerable = type.GetInterfaces()
            .Append(type)
            .FirstOrDefault(item => item.IsGenericType && item.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        if (enumerable is not null)
        {
            elementType = enumerable.GetGenericArguments()[0];
            return true;
        }

        elementType = null!;
        return false;
    }

    private static void RequireToken(JToken token, JTokenType expected, string path)
    {
        if (token.Type != expected)
        {
            Reject(path, $"expected {expected}");
        }
    }

    private static void RequireString(JToken token, string path, Func<string, bool> predicate)
    {
        RequireToken(token, JTokenType.String, path);
        if (!predicate(token.Value<string>()!))
        {
            Reject(path, "string value has an invalid format");
        }
    }

    private static void RequireInteger(JToken token, Type type, string path)
    {
        RequireToken(token, JTokenType.Integer, path);
        var value = token.Value<long>();
        if (type == typeof(int) && (value < int.MinValue || value > int.MaxValue))
        {
            Reject(path, "integer is outside the supported range");
        }
    }

    private static void RequireNumber(JToken token, string path)
    {
        if (token.Type is not (JTokenType.Integer or JTokenType.Float))
        {
            Reject(path, "expected a number");
        }
    }

    private static bool IsDateTimeOffset(string value)
    {
        return DateTimeOffsetPattern.IsMatch(value)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    private static bool IsCanonicalBase64(string value)
    {
        try
        {
            var bytes = Convert.FromBase64String(value);
            return Convert.ToBase64String(bytes) == value;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static bool IsCanonicalDecimal(string value)
    {
        if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        return string.Equals(value, number.ToString("G29", CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    private static void ValidateGeneralVersion(JToken token, string path)
    {
        var version = token as JObject ?? throw new InvalidDataException($"Invalid data at {path}: an object is required.");

        var requiredNames = new[]
        {
            nameof(HRTDB.Domain.Models.GeneralVersion.Major),
            nameof(HRTDB.Domain.Models.GeneralVersion.Minor),
            nameof(HRTDB.Domain.Models.GeneralVersion.Patch),
            nameof(HRTDB.Domain.Models.GeneralVersion.Revision),
            nameof(HRTDB.Domain.Models.GeneralVersion.Type),
        };
        var optionalNames = new[]
        {
            nameof(HRTDB.Domain.Models.GeneralVersion.Tag),
            nameof(HRTDB.Domain.Models.GeneralVersion.Hash),
            nameof(HRTDB.Domain.Models.GeneralVersion.Build),
            nameof(HRTDB.Domain.Models.GeneralVersion.Comment),
        };
        var names = requiredNames.Concat(optionalNames).ToArray();
        foreach (var property in version!.Properties())
        {
            if (!names.Contains(property.Name, StringComparer.Ordinal))
            {
                Reject(path, "unknown member");
            }
        }

        foreach (var name in requiredNames)
        {
            var property = version.Property(name, StringComparison.Ordinal);
            if (property is null)
            {
                Reject($"{path}.{name}", "required member is missing");
            }

            if (name == nameof(HRTDB.Domain.Models.GeneralVersion.Type))
            {
                RequireString(property!.Value, $"{path}.{name}", value =>
                    Enum.GetNames<HRTDB.Domain.Enums.VersionType>().Contains(value, StringComparer.Ordinal));
                continue;
            }

            RequireInteger(property!.Value, typeof(int), $"{path}.{name}");
            if (property.Value.Value<int>() < 0)
            {
                Reject($"{path}.{name}", "version components cannot be negative");
            }
        }

        foreach (var name in optionalNames)
        {
            var property = version.Property(name, StringComparison.Ordinal);
            if (property is not null && property.Value.Type is not (JTokenType.Null or JTokenType.String))
            {
                Reject($"{path}.{name}", "expected a string or null");
            }
        }
    }

    private static void Reject(string path, string reason) => throw new InvalidDataException($"Invalid data at {path}: {reason}.");
}
