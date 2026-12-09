using System.Text;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Exports;

/// <summary>FR-030: the CSV exports open safely in a spreadsheet, with every name intact.</summary>
public class CsvExportTests
{
    [Theory]
    [InlineData("Dana Player", "Dana Player")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("Smith, Jo", "\"Smith, Jo\"")]
    [InlineData("Jo \"JJ\" Smith", "\"Jo \"\"JJ\"\" Smith\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    [InlineData("two\r\nlines", "\"two\r\nlines\"")]
    [InlineData(" padded ", "\" padded \"")]
    [InlineData("Zoë Ångström", "Zoë Ångström")]
    public void A_field_is_quoted_only_when_it_must_be(string? value, string expected) => Assert.Equal(expected, Csv.Field(value));

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("+44 7700", "'+44 7700")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tcmd", "'\tcmd")]
    [InlineData("\rcmd", "\"'\rcmd\"")]
    public void A_field_a_spreadsheet_would_run_as_a_formula_is_kept_as_text(string value, string expected) =>
        Assert.Equal(expected, Csv.Field(value));

    [Fact]
    public void Rows_end_with_CRLF_and_fields_are_comma_separated()
    {
        var csv = Csv.Write([["Name", "1st"], ["Dana, P", "=CATAN"]]);
        Assert.Equal("Name,1st\r\n\"Dana, P\",'=CATAN\r\n", csv);
    }

    [Fact]
    public void A_file_is_UTF8_with_a_byte_order_mark()
    {
        var bytes = Csv.Bytes("Zoë\r\n");
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes.Take(3).ToArray());
        Assert.Equal("Zoë\r\n", Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }
}
