using CvCare.Domain.Evidence;
using CvCare.Domain.Grounding;

namespace CvCare.Domain.Jobs;

/// <summary>Index a profile once for the whole advert. The same term rules as JobTerms.Overlaps apply.</summary>
public sealed class EvidenceIndex
{
    private readonly Dictionary<string, List<int>> _positions = [];
    private readonly Citation[] _facts;

    public EvidenceIndex(FactBook book)
    {
        _facts = [.. book.All.Select(Citation.Of)];
        foreach ((int index, Citation fact) in _facts.Index())
        {
            foreach (string term in Terms.Words(fact.Text))
            {
                if (!_positions.TryGetValue(term, out List<int>? positions))
                {
                    _positions[term] = positions = [];
                }

                positions.Add(index);
            }
        }
    }

    // Multiple matching terms still cite the fact just once, in profile order.
    public Citation[] Find(IEnumerable<string> keywords)
    {
        HashSet<int> matches = [];
        foreach (string word in keywords)
        {
            if (_positions.TryGetValue(Terms.Normalize(word), out List<int>? positions))
            {
                matches.UnionWith(positions);
            }
        }

        return [.. matches.Order().Select(i => _facts[i])];
    }
}
