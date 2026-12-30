using CvCare.Domain.Jobs;

namespace CvCare.Application.Discovery;

/// <summary>Only an explicit link joins identities. Neither source URLs nor past applications are rewritten.</summary>
public sealed class Shortlist
{
    private readonly Dictionary<string, Opportunity> _byId;
    private readonly Dictionary<Guid, Opportunity[]> _groups;
    private readonly Dictionary<string, List<Opportunity>> _candidates = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly Dictionary<string, JobObservation> _fields = [];

    public IReadOnlyList<Opportunity> All { get; }
    public Opportunity[] Active { get; }
    public Opportunity[] Archived { get; }

    public Shortlist(IReadOnlyList<Opportunity> all)
    {
        All = all;
        _byId = all.ToDictionary(j => j.Identity);
        _groups = all.Where(j => j.Group.HasValue).GroupBy(j => j.Group!.Value)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(j => j.Preferred).ToArray());
        Active = [.. all.Where(j => !j.Archived && (j.Group is null || j.Preferred))];
        Archived = [.. all.Where(j => j.Archived && (j.Group is null || j.Preferred))];
        foreach (var job in all.Where(j => !j.Archived))
        {
            var fields = job.Check?.Latest ?? AdvertEvidence.Original(job);
            _fields[job.Identity] = fields;
            if (Key(fields) is { } key)
            {
                if (!_candidates.TryGetValue(key, out var bucket))
                {
                    _candidates[key] = bucket = [];
                }
                bucket.Add(job);
            }
        }
    }

    public static bool Valid(IReadOnlyList<Opportunity> jobs)
    {
        if (!jobs.All(j => j is { Usable: true }))
        {
            return false;
        }

        HashSet<string> ids = [.. jobs.Select(j => j.Identity)];
        return ids.Count == jobs.Count && jobs.All(j => j.Separate.All(id => id != j.Identity && ids.Contains(id)))
            && jobs.Where(j => j.Group.HasValue).GroupBy(j => j.Group).All(g => g.Count() >= 2
                && g.Count(j => j.Preferred) == 1 && g.All(j => j.Archived == g.First().Archived));
    }

    public Opportunity? Find(Opportunity job) => _byId.GetValueOrDefault(job.Identity);

    public Opportunity[] Sources(Opportunity job) =>
        Find(job) is { Group: { } id } ? _groups[id] : [Find(job) ?? job];

    private static string? Key(JobObservation f)
    {
        if (f.Employer.Length == 0 || f.Role.Length == 0)
        {
            return null;
        }

        string role = f.Employer + "\n" + f.Role;
        if (f.Reference.Length > 0)
        {
            return role + "\nref:" + f.Reference;
        }

        return f.Location.Length > 0 && f.ReadAt != default && f.Requirements.Count(r => r.Length >= 24) >= 2
            ? role + "\nlocation:" + f.Location : null;
    }

    public JobObservation Fields(Opportunity job) =>
        _fields.GetValueOrDefault(job.Identity) ?? job.Check?.Latest ?? AdvertEvidence.Original(job);

    public Opportunity? Suggest(Opportunity job)
    {
        string identity = job.Identity;
        var fields = Fields(job);
        if (Key(fields) is not { } key || !_candidates.TryGetValue(key, out var candidates))
        {
            return null;
        }

        foreach (var other in candidates)
        {
            if (ReferenceEquals(job, other) || other.Identity == identity || job.Group is not null && other.Group == job.Group
                || AreSeparate(job, other))
            {
                continue;
            }

            var b = _fields[other.Identity];
            if (fields.Location.Length > 0 && b.Location.Length > 0 && !AdvertEvidence.Equal(fields.Location, b.Location))
            {
                continue;
            }

            if (fields.Reference.Length > 0 && b.Reference.Length > 0)
            {
                if (AdvertEvidence.Equal(fields.Reference, b.Reference))
                {
                    return other;
                }
                continue;
            }

            if (fields.Location.Length > 0 && AdvertEvidence.Equal(fields.Location, b.Location)
                && fields.Requirements.Intersect(b.Requirements, StringComparer.OrdinalIgnoreCase)
                    .Count(r => r.Length >= 24) >= 2 && fields.ReadAt != default && b.ReadAt != default)
            {
                return other;
            }
        }
        return null;
    }

    public Opportunity[] Link(Opportunity first, Opportunity second)
    {
        var a = Find(first);
        var b = Find(second);
        if (a is null || b is null || a.Archived || b.Archived || a.Identity == b.Identity
            || a.Group.HasValue && a.Group == b.Group)
        {
            return [.. All];
        }

        Guid group = a.Group ?? b.Group ?? Guid.NewGuid();
        HashSet<string> ids = [.. Sources(a).Concat(Sources(b)).Select(j => j.Identity)];
        return [.. All.Select(j => ids.Contains(j.Identity)
            ? j with { Group = group, Preferred = j.Identity == a.Identity, Separate = [.. j.Separate.Where(id => !ids.Contains(id))] }
            : j)];
    }

    public bool AreSeparate(Opportunity first, Opportunity second) =>
        Sources(first).Any(a => a.Separate.Count > 0 && Sources(second).Any(b => a.Separate.Contains(b.Identity)));

    public Opportunity[] Separate(Opportunity first, Opportunity second, bool keep)
    {
        var a = Sources(first);
        var b = Sources(second);
        Opportunity Mark(Opportunity job, Opportunity[] others) => job with
        {
            Separate = keep ? [.. job.Separate.Union(others.Select(j => j.Identity))]
                : [.. job.Separate.Except(others.Select(j => j.Identity))],
        };
        return [.. All.Select(j => a.Contains(j) ? Mark(j, b) : b.Contains(j) ? Mark(j, a) : j)];
    }

    public Opportunity[] Prefer(Opportunity job) =>
        [.. All.Select(j => j.Group.HasValue && j.Group == job.Group ? j with { Preferred = j.Identity == job.Identity } : j)];

    public Opportunity[] Archive(Opportunity job) =>
        [.. All.Select(j => j.Identity == job.Identity || j.Group.HasValue && j.Group == job.Group
            ? j with { Archived = !j.Archived } : j)];

    public Opportunity[] Unlink(Opportunity job, bool remove = false)
    {
        var group = Find(job)?.Group;
        var others = Sources(job).Where(j => j.Identity != job.Identity).ToArray();
        Opportunity Repair(Opportunity j)
        {
            if (remove && j.Separate.Contains(job.Identity))
            {
                j = j with { Separate = [.. j.Separate.Where(id => id != job.Identity)] };
            }
            if (j.Group is null || j.Group != group)
            {
                return j;
            }
            return j.Identity == job.Identity || others.Length < 2
                ? j with { Group = null, Preferred = false }
                : j with { Preferred = j.Identity == others[0].Identity };
        }
        return [.. All.Where(j => !remove || j.Identity != job.Identity).Select(Repair)];
    }
}
