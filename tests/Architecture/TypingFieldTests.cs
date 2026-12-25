using System.Text.RegularExpressions;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// A field that listens as you type binds its text with <c>@bind</c>. With <c>value="@…"</c> and <c>@oninput</c> the server's
/// answer to an earlier key is written over what was typed since, so on a slow connection letters go missing.
/// </summary>
public partial class TypingFieldTests
{
    [Fact]
    public void No_field_writes_its_own_text_back_while_it_is_typed_in()
    {
        var src = Path.Combine(HelpTests.RepositoryRoot(), "src");
        var wrong = Directory.GetFiles(src, "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj"))
            .SelectMany(f => Field().Matches(File.ReadAllText(f)).Where(m => m.Value.Contains("@oninput", StringComparison.Ordinal) && Value().IsMatch(m.Value))
                .Select(m => $"{Path.GetFileName(f)}: {m.Value.ReplaceLineEndings(" ")}"))
            .ToList();

        Assert.True(wrong.Count == 0, "Bind these with @bind and @bind:event=\"oninput\":\n" + string.Join('\n', wrong));
    }

    // To the end of the tag: a lambda's => inside a quoted value is not its end.
    [GeneratedRegex("""<(?:input|textarea)\b(?:"[^"]*"|'[^']*'|[^>"'])*>""")]
    private static partial Regex Field();

    [GeneratedRegex("""\svalue="@""")]
    private static partial Regex Value();
}
