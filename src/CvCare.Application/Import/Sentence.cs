using System.Text.RegularExpressions;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Grounding;

namespace CvCare.Application.Import;

/// <summary>One sentence or list item someone wrote, and the line over the list it stands in.</summary>
internal sealed partial record Sentence(string Text, string Heading)
{
    // The same letters at the same places, with the quotes and dashes that a model or a keyboard may write otherwise.
    private readonly string _plain = Plain(Text);

    public string PlainText => _plain;

    /// <summary>Whether it is about something not done, not finished or only wished for: "I want to learn Rust".</summary>
    public bool Doubtful { get; } = Denial.In($"{Heading} {Text}") || Doubt().IsMatch(Plain($"{Heading} {Text}"));

    /// <summary>Whether someone else is in it, who may be the one it is about.</summary>
    public bool HasOthers { get; } = Others().IsMatch(Plain($"{Heading} {Text}"));

    /// <summary>Splits a text at full stops and line ends, but not after "Ltd.", nor where a line was only wrapped.</summary>
    public static Sentence[] AllIn(string text)
    {
        List<Sentence> sentences = [];
        string heading = "";
        foreach (string line in Wrapped().Replace(text.ReplaceLineEndings("\n"), " ").Split('\n'))
        {
            // A list ends at a blank line, unless that only sets it apart from its heading.
            if (string.IsNullOrWhiteSpace(line))
            {
                heading = sentences is [.., { Heading: "", Text: var last }] && last == heading ? heading : "";
                continue;
            }

            sentences.AddRange(End().Split(line).Select(part => PromptInput.OneLine(part).TrimStart('-', '*', '•', ' '))
                .Where(part => part.Length > 0).Select(part => new Sentence(part, heading)));
            heading = line.TrimEnd().EndsWith(':') && sentences.Count > 0 ? sentences[^1].Text : heading;
        }

        return [.. sentences];
    }

    /// <summary>Where these very words stand in it, whole, or -1.</summary>
    public int Find(string words)
    {
        string sought = Plain(PromptInput.OneLine(words));
        for (int at = 0; sought.Length > 0 && (at = _plain.IndexOf(sought, at, StringComparison.OrdinalIgnoreCase)) >= 0; at++)
        {
            if (StartsWord(at) && EndsWord(at + sought.Length))
            {
                return at;
            }
        }

        return -1;
    }

    // "Java" isn't in "JavaScript", "C" isn't in "C#", and "founder" isn't in "co-founder".
    private bool StartsWord(int at) => at == 0 || !(char.IsLetterOrDigit(_plain[at]) && _plain[at - 1] is var before
        && (char.IsLetterOrDigit(before) || before is '-' or '/' && char.IsLetterOrDigit(_plain[Math.Max(0, at - 2)])));

    private bool EndsWord(int end) => end == _plain.Length || !(char.IsLetterOrDigit(_plain[end - 1])
        && (char.IsLetterOrDigit(_plain[end]) || _plain[end] is '#' or '+' or '%'
            || _plain[end] == '.' && end + 1 < _plain.Length && char.IsLetterOrDigit(_plain[end + 1])));

    private static string Plain(string text) => text.Replace('’', '\'').Replace('‘', '\'')
        .Replace('“', '"').Replace('”', '"').Replace('–', '-').Replace('—', '-');

    // The next line goes on in small letters, or this one stops where nothing can end, or before its "never" is over.
    [GeneratedRegex(@"(?<![.!?:;\n])\n(?=\p{Ll})|(?<=\b(?:a|an|the|to|of|in|at|on|by|for|from|with|and|or|using|than|as))\n(?=\p{L})"
        + @"|(?<=\b(?:never|not|no|n't)\b[^\n.!?:;]*)\n(?=\p{L})")]
    private static partial Regex Wrapped();

    [GeneratedRegex("""
        (?<=[.!?])(?<!\b(?:St|Dr|Mr|Mrs|Ms|Sr|Jr|Prof|Ltd|Inc|Co|Corp|No|e\.g|i\.e|B\.?Sc|M\.?Sc|Ph\.?D|\p{Lu}
        |Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sept?|Oct|Nov|Dec)\.)\s+
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex End();

    [GeneratedRegex("""
        \bI(?:'m|'ve|'d|\ am|\ have|\ had|\ would)?(?:\ \w+)?\ (?:want(?:ed)?|hop(?:e|ed|ing)|wish(?:ed)?|tr(?:y|ied|ying)|fail(?:ed)?|love\ to|like\ to)\b
        |\bapplied\ for\b|\b(?:to|still|am|I'm|currently|now)\ learn(?:ing)?\b|\blearn(?:ing)?:|\black(?:ed|ing)?\b
        |\b(?:none|neither|nor|unfinished|dropped\ out)\b|\b(?:nie|nicht|kein\w*|nunca|jamais|pas|no\ he)\b|\?$
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex Doubt();

    [GeneratedRegex("""
        \b(?:my|our|his|her|their)\ (?:\w+\ )?(?:manager|boss|director|mentor|lead|colleagues?|co-?workers?|predecessor|partner|friends?
        |wife|husband|brother|sister|father|mother|dad|mum|mom|son|daughter)\b
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant)]
    private static partial Regex Others();
}
