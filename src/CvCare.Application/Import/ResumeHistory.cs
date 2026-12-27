using System.Text;
using CvCare.Domain.Common;
using CvCare.Domain.Profiles;

namespace CvCare.Application.Import;

/// <summary>Read either column order. A new date range always ends the previous employer's evidence.</summary>
internal sealed class ResumeHistory(List<ResumeLine> lines)
{
    private readonly ResumeDates?[] _dates = [.. lines.Select(l => l.Bullet ? null : ResumeDates.Find(l.Text))];

    public List<string> Work(List<Role> roles)
    {
        List<string> remaining = [];
        bool datesFirst = _dates.FirstOrDefault() is { Before.Length: 0 };
        List<Achievement>? achievements = null;
        StringBuilder bullet = new();
        for (int i = 0; i < lines.Count; i++)
        {
            ResumeLine line = lines[i];
            int date = datesFirst || line.Bullet || _dates[i] is not null ? i : FollowingDate(i);
            if (_dates[date] is { } range)
            {
                FinishBullet();
                achievements = null;
                Entry? entry = date == i && range.Before.Length == 0
                    ? Columns(i, range) : Titled(i, date, range);
                if (entry is { Organization.Length: > 0 } && range.Period is { } period)
                {
                    achievements = [];
                    roles.Add(new Role(FactId.New(), entry.Title, entry.Organization, entry.Location, period, achievements));
                    i = entry.Last;
                }
                else
                {
                    for (; i < date; i++)
                    {
                        remaining.Add(lines[i].Text);
                    }

                    remaining.Add(lines[i].Text);
                }
            }
            else if (achievements is null)
            {
                remaining.Add(line.Text);
            }
            else if (line.Bullet)
            {
                FinishBullet();
                bullet.Append(line.Text);
            }
            else if (bullet.Length > 0)
            {
                bullet.Append(' ').Append(line.Text);
            }
            else
            {
                achievements.Add(new Achievement(FactId.New(), line.Text));
            }
        }

        FinishBullet();
        return remaining;

        void FinishBullet()
        {
            if (bullet.Length > 0)
            {
                achievements!.Add(new Achievement(FactId.New(), bullet.ToString()));
                bullet.Clear();
            }
        }
    }

    public IEnumerable<Education> Study()
    {
        for (int i = 0; i < lines.Count; i++)
        {
            int date = _dates[i] is null ? FollowingDate(i) : i;
            if (_dates[date] is { Period: { } period } range)
            {
                Entry? entry = date == i && range.Before.Length == 0
                    ? Columns(i, range) : Titled(i, date, range);
                if (entry is not null)
                {
                    string school = string.Join(", ", new[] { entry.Organization, entry.Location }.Where(s => s.Length > 0));
                    yield return new Education(FactId.New(), entry.Title, school, period);
                    i = entry.Last;
                    continue;
                }
            }

            string[] fields = Split(lines[i].Text);
            string institution = fields.ElementAtOrDefault(1) ?? "";
            if (fields.Length == 1 && Plain(i) && Plain(i + 1) && School(lines[i + 1].Text))
            {
                institution = lines[++i].Text;
            }

            yield return new Education(FactId.New(), fields[0], institution, null);
        }
    }

    // The first column holds dates and sometimes a location, the second title and organization.
    private Entry? Columns(int i, ResumeDates range)
    {
        if (!Plain(i + 1))
        {
            return null;
        }

        int title = i + 1;
        string location = range.After;
        if (location.Length == 0 && Plain(i + 2) && Plain(i + 3) && !Plain(i + 4))
        {
            location = lines[title++].Text;
        }

        if (Plain(title + 1))
        {
            return new Entry(lines[title].Text, lines[title + 1].Text, location, title + 1);
        }

        string[] fields = Split(lines[title].Text);
        return fields.Length == 2 ? new Entry(fields[0], fields[1], location, title) : null;
    }

    private int FollowingDate(int i)
    {
        if (i + 1 < lines.Count && _dates[i + 1] is { } next)
        {
            return next.Before.Length == 0 || Split(next.Before).Length == 1 ? i + 1 : i;
        }

        return Plain(i + 1) && i + 2 < lines.Count && _dates[i + 2] is { Before.Length: 0 }
            && Split(lines[i + 1].Text).Length == 1 ? i + 2 : i;
    }

    private Entry? Titled(int i, int date, ResumeDates range)
    {
        if (date == i + 2)
        {
            return new Entry(lines[i].Text, lines[i + 1].Text, range.After, date);
        }

        string[] fields = Split(date == i ? range.Before : lines[i].Text);
        string organization = fields.ElementAtOrDefault(1) ?? "";
        if (date > i && range.Before.Length > 0)
        {
            if (organization.Length > 0)
            {
                return null;
            }

            organization = range.Before;
        }

        return fields[0].Length == 0 ? null : new Entry(fields[0], organization, range.After, date);
    }

    private bool Plain(int i) => i < lines.Count && !lines[i].Bullet && _dates[i] is null;

    private static bool School(string line) =>
        line.Contains("University", StringComparison.OrdinalIgnoreCase)
        || line.Contains("College", StringComparison.OrdinalIgnoreCase)
        || line.Contains("School", StringComparison.OrdinalIgnoreCase)
        || line.Contains("Institute", StringComparison.OrdinalIgnoreCase);

    private static string[] Split(string line) =>
        line.Split([" at ", " | ", ", ", " · ", " — ", " – ", " - "], 2, StringSplitOptions.TrimEntries);

    private sealed record Entry(string Title, string Organization, string Location, int Last);
}
