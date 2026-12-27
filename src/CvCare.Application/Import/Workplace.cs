using System.Text.RegularExpressions;

namespace CvCare.Application.Import;

/// <summary>Where a job was, among all the places someone writes about. What is said of one isn't said of another.</summary>
internal sealed partial class Workplace(string employer, IReadOnlyList<string> all)
{
    /// <summary>Whether a title there is one held here: "a designer at Acme and an engineer at Beta".</summary>
    public bool HasTitle(Sentence sentence, int at)
    {
        return Named(sentence).FirstOrDefault(place => place.At > at) is (var end, { } next)
                ? IsHere(next) && !Somewhere().IsMatch(sentence.PlainText[at..end])
            : Named(sentence).LastOrDefault().Name is { } before ? IsHere(before)
            : employer.Length == 0 || !Somewhere().IsMatch(sentence.PlainText);
    }

    /// <summary>Whether something there was done here: under the last place named before it, or else the next.</summary>
    public bool Has(Sentence sentence, int at)
    {
        (int At, string Name)[] places = [.. Named(sentence)];
        return places.Length == 0 || IsHere((places.LastOrDefault(place => place.At <= at) is { Name: not null } before ? before : places[0]).Name);
    }

    private IEnumerable<(int At, string Name)> Named(Sentence sentence) => all
        .Select(name => (At: sentence.Find(name), Name: name)).Where(place => place.At >= 0).OrderBy(place => place.At);

    private bool IsHere(string name) => name.Equals(employer, StringComparison.OrdinalIgnoreCase);

    // It is somewhere that the model didn't give as an employer, so the title goes with that.
    [GeneratedRegex(@"\bat\s+\w|\b(?:for|joined)\s+\p{Lu}")]
    private static partial Regex Somewhere();
}
