namespace AIBrowser.Shared.Extensions;

public static class StringExtensions
{
    public static string Truncate(this string? value, int maxLength, string suffix = "...")
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value ?? string.Empty;

        if (maxLength <= suffix.Length)
            return value[..maxLength];

        return string.Concat(value.AsSpan(0, maxLength - suffix.Length), suffix);
    }

    public static string NormalizeWhitespace(this string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var chars = new char[value.Length];
        int idx = 0;
        bool prevWs = true;
        foreach (char c in value)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!prevWs)
                {
                    chars[idx++] = c is '\n' or '\r' ? '\n' : ' ';
                    prevWs = true;
                }
            }
            else
            {
                chars[idx++] = c;
                prevWs = false;
            }
        }
        return new string(chars, 0, idx).Trim();
    }

    public static string SafeFileName(this string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "file";

        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(input.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? "file" : cleaned.Truncate(120, string.Empty);
    }
}
