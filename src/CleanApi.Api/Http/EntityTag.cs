using System.Globalization;

namespace CleanApi.Api.Http;

/// <summary>
/// Maps an entity <c>Version</c> to and from HTTP entity tags: <c>ETag: "3"</c> on reads, <c>If-Match: "3"</c> on writes.
/// </summary>
internal static class EntityTag
{
    public static string Format(int version) => $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    /// <summary>
    /// Parses an <c>If-Match</c> header. No header, or <c>*</c>, means "any version" (<paramref name="version"/> is null).
    /// Returns <see langword="false"/> for anything else that is not a single tag created by <see cref="Format"/>.
    /// </summary>
    public static bool TryParseIfMatch(string? header, out int? version)
    {
        version = null;

        var value = header?.Trim();
        if (string.IsNullOrEmpty(value) || value == "*")
        {
            return true;
        }

        if (value.StartsWith("W/", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        if (value.Length < 3 || value[0] != '"' || value[^1] != '"'
            || !int.TryParse(value[1..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed <= 0)
        {
            return false;
        }

        version = parsed;
        return true;
    }
}
