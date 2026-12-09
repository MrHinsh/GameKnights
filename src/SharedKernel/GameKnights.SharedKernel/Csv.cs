using System.Text;

namespace GameKnights.SharedKernel;

/// <summary>
/// CSV for the paper fallback (FR-030): RFC 4180 rows with CRLF line ends, a field quoted when it holds a
/// comma, quote, line break or edge space, and a field a spreadsheet would run as a formula (starting with
/// =, +, -, @, tab or carriage return) prefixed with an apostrophe so it shows as text. Files are UTF-8
/// with a byte order mark, so Excel reads names with accents correctly.
/// </summary>
public static class Csv
{
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];

    /// <summary>One field, escaped.</summary>
    public static string Field(string? value)
    {
        var text = value ?? "";
        if (text.Length > 0 && FormulaStarts.Contains(text[0]))
        {
            text = "'" + text;
        }

        var quote = text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r')
            || (text.Length > 0 && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])));
        return quote ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;
    }

    /// <summary>The rows as CSV text, each ending CRLF.</summary>
    public static string Write(IEnumerable<IEnumerable<string?>> rows)
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            sb.Append(string.Join(",", row.Select(Field))).Append("\r\n");
        }

        return sb.ToString();
    }

    /// <summary>The text as a UTF-8 file with a byte order mark.</summary>
    public static byte[] Bytes(string csv) => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv)];
}
