using System.Text.RegularExpressions;
using CvCare.Application.Tailoring.Stages;
using CvCare.Domain.Common;

namespace CvCare.Application.Import;

/// <summary>What the user wrote about themselves. A model points at the parts, and only what stands there comes out, in
/// the user's own words: nothing here ever returns a word that a model wrote.</summary>
internal sealed partial class OwnWords(string text)
{
    private readonly Sentence[] _sentences = Sentence.AllIn(text);

    /// <summary>The name as it is written, if it is said outright somewhere, and otherwise nothing.</summary>
    public string Said(string name) => Say(name, (_, _) => true);

    /// <summary>A skill that is the user's own and not a colleague's.</summary>
    public string Skill(string name) => Say(name, (index, _) => !IsOfOthers(_sentences[index]));

    /// <summary>A title that is the user's: "assistant to the CEO" doesn't make a CEO.</summary>
    /// <param name="place">Where it was held, when it is the title of a job.</param>
    public string Title(string name, Workplace? place = null) => Say(name,
        (index, at) => IsOwn(_sentences[index], at, name) && place?.HasTitle(_sentences[index], at) is not false);

    /// <summary>A qualification that the next sentence doesn't take back.</summary>
    public string Qualification(string name) => Say(name, (index, at) => IsOwn(_sentences[index], at, name)
        && !Without().IsMatch(_sentences[index].PlainText[..at])
        && !(index + 1 < _sentences.Length && _sentences[index + 1] is { Doubtful: true } next && Unfinished().IsMatch(next.PlainText)));

    /// <summary>The part of a sentence that a model quotes, or the whole of it where the part alone would say more than
    /// the user did: "built the API" out of "I helped my manager who built the API". Null when it says nothing the user
    /// did.</summary>
    public string? Copied(string quote, Workplace? place = null)
    {
        foreach (Sentence sentence in _sentences)
        {
            int at = sentence.Find(quote);
            if (at < 0 || place?.Has(sentence, at) is false)
            {
                continue;
            }

            if (sentence.Doubtful || IsOfOthers(sentence))
            {
                return null;
            }

            int end = at + PromptInput.OneLine(quote).Length;
            (string before, string after) = (sentence.PlainText[..at], sentence.PlainText[end..]);
            bool whole = !Opening().IsMatch(before) || !Closing().IsMatch(after) || Limits().IsMatch($"{sentence.Heading} {before} {after}");
            return Tidy(whole ? sentence.Text : sentence.Text[at..end]);
        }

        return null;
    }

    /// <summary>The dates in the words quoted, when they give both ends to the month.</summary>
    public Period? Dates(string quote, Workplace? place = null)
    {
        foreach ((int index, Sentence sentence) in _sentences.Index())
        {
            if (sentence.Find(quote) is >= 0 and var at && place?.Has(sentence, at) is not false)
            {
                return WrittenDates.Read(sentence.PlainText, at, at + PromptInput.OneLine(quote).Length,
                    _sentences.ElementAtOrDefault(index + 1)?.PlainText ?? "");
            }
        }

        return null;
    }

    private string Say(string name, Func<int, int, bool> fits)
    {
        string plain = PromptInput.OneLine(name);
        for (int index = 0; index < _sentences.Length; index++)
        {
            Sentence sentence = _sentences[index];
            if (!sentence.Doubtful && sentence.Find(plain) is >= 0 and var at && fits(index, at))
            {
                return sentence.Text.Substring(at, plain.Length);
            }
        }

        return "";
    }

    private static bool IsOfOthers(Sentence sentence) => sentence.HasOthers && !Oneself().IsMatch(sentence.PlainText);

    private static bool IsOwn(Sentence sentence, int at, string name) => !sentence.HasOthers
        && !Lesser().IsMatch(sentence.PlainText[..at])
        && !Belonging().IsMatch(sentence.PlainText[Math.Min(sentence.PlainText.Length, at + name.Length)..]);

    // "I moved" is "Moved" on a CV. Where a verb needs its "I", the sentence stays as it is.
    private static string Tidy(string words)
    {
        string bare = Subject().Replace(words.Trim(' ', ',', ';', ':'), "").TrimEnd('.');
        return bare.Length == 0 ? bare : char.ToUpperInvariant(bare[0]) + bare[1..];
    }

    [GeneratedRegex(@"^(?:(?:and|then|also) )*I(?:['’]ve| have)?(?: also)? (?!(?:been|was|am|had|have|can|could|would|will|do|did)\b)(?=\p{Ll})", RegexOptions.IgnoreCase)]
    private static partial Regex Subject();

    [GeneratedRegex(@"\b(?:I|I'\w+|we|me)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Oneself();

    [GeneratedRegex(@"^\W*$|[,;:(]\s*$|\b(?:I|I've|I have|and|also|then|where)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Opening();

    [GeneratedRegex(@"^\s*(?:$|[.,;:!)]|(?:and|but|while|where)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Closing();

    [GeneratedRegex(@"\b(?:my|our|his|her|their|we|he|she|they|help\w*|teams?|assist\w*|support\w*|contribut\w*|nearly|almost|part)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Limits();

    [GeneratedRegex(@"(?:\b(?:assistant|associate|deputy|vice|junior|trainee|apprentice|student|acting|interim|intern|aspiring|future)|\b(?:to|for|by|under|with|alongside)(?: (?:the|a|an|my|our|its))?)[ -]+$", RegexOptions.IgnoreCase)]
    private static partial Regex Lesser();

    [GeneratedRegex(@"^(?:'s?\b| (?:assistant|intern|trainee|apprentice)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Belonging();

    [GeneratedRegex(@"\b(?:without|failed)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Without();

    [GeneratedRegex(@"\b(?:it|that|finish\w*|complet\w*|graduat\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Unfinished();
}
