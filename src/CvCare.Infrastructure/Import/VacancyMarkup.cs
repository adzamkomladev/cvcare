using System.Text.Json;
using System.Text.RegularExpressions;

namespace CvCare.Infrastructure.Import;

/// <summary>Look only for an inline JobPosting. No scripts run and no linked resources are resolved.</summary>
internal static partial class VacancyMarkup
{
    // A missing result means use visible text. An ambiguous listing needs the user to paste one job.
    public static string? Extract(string html, out string[] metadata)
    {
        metadata = [];
        string? result = null;
        foreach (Match block in Data().Matches(html))
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(block.Groups["json"].Value);
                foreach (JsonElement posting in Postings(document.RootElement))
                {
                    string description = Text(posting, "description");
                    if (description.Length == 0)
                    {
                        continue;
                    }

                    string title = Text(posting, "title");
                    if (title.Length > 0 && posting.TryGetProperty("hiringOrganization", out JsonElement employer)
                        && employer.ValueKind == JsonValueKind.Object && Text(employer, "name") is { Length: > 0 } name)
                    {
                        title += " at " + name;
                    }

                    string job = title.Length == 0 ? description : title + "\n" + description;
                    if (posting.TryGetProperty("identifier", out var id) && id.ValueKind == JsonValueKind.Object
                        && Text(id, "value") is { Length: > 0 and <= 80 } reference)
                    {
                        job += "\nJob reference: " + reference;
                    }

                    if (posting.TryGetProperty("jobLocation", out var place) && place.ValueKind == JsonValueKind.Object
                        && place.TryGetProperty("address", out var address) && address.ValueKind == JsonValueKind.Object
                        && Text(address, "addressLocality") is { Length: > 0 and <= 160 } location)
                    {
                        job += "\nLocation: " + location;
                    }

                    if (Text(posting, "validThrough") is { Length: 10 } date
                        && DateOnly.TryParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out _))
                    {
                        job += "\nCloses " + date;
                    }

                    var terms = Contract(posting).ToArray();
                    if (result is not null && (result != job || !metadata.SequenceEqual(terms)))
                    {
                        metadata = [];
                        return "";
                    }
                    metadata = terms;

                    result = job;
                }
            }
            catch (Exception problem) when (problem is JsonException or InvalidOperationException)
            {
                // Ignore malformed metadata, including invalid JSON string escapes.
            }
        }

        return result;
    }

    private static IEnumerable<string> Contract(JsonElement job)
    {
        if (Text(job, "jobLocationType") == "TELECOMMUTE")
        {
            yield return "Remote";
        }
        if (Text(job, "employmentType") is { Length: > 0 and <= 60 } kind)
        {
            yield return kind.Replace('_', '-');
        }
        if (job.TryGetProperty("applicantLocationRequirements", out var area) && area.ValueKind == JsonValueKind.Object
            && Text(area, "name") is { Length: > 0 and <= 80 } name)
        {
            yield return "Eligible location: " + name;
        }
        if (job.TryGetProperty("baseSalary", out var pay) && pay.ValueKind == JsonValueKind.Object
            && Text(pay, "currency") is { Length: 3 } code && code.All(char.IsAsciiLetterUpper)
            && pay.TryGetProperty("value", out var amount) && amount.ValueKind == JsonValueKind.Object
            && Text(amount, "unitText") is "YEAR" or "MONTH" or "DAY" or "HOUR")
        {
            string Number(string field) => amount.TryGetProperty(field, out var value)
                && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var n) && n > 0
                    ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : "";
            string fixedPay = Number("value");
            string min = Number("minValue");
            string max = Number("maxValue");
            string details = fixedPay.Length > 0 ? code + " " + fixedPay
                : min.Length > 0 && max.Length > 0 ? $"{code} {min}–{max}"
                : min.Length > 0 ? $"From {code} {min}" : max.Length > 0 ? $"Up to {code} {max}" : "";
            if (details.Length > 0)
            {
                yield return $"Base salary · {details}/{Text(amount, "unitText")}";
            }
        }
    }

    private static IEnumerable<JsonElement> Postings(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement job in node.EnumerateArray().SelectMany(Postings))
            {
                yield return job;
            }
        }
        else if (node.ValueKind == JsonValueKind.Object)
        {
            if (node.TryGetProperty("@type", out JsonElement type) && IsJob(type))
            {
                yield return node;
            }

            if (node.TryGetProperty("@graph", out JsonElement graph))
            {
                foreach (JsonElement job in Postings(graph))
                {
                    yield return job;
                }
            }
        }
    }

    private static bool IsJob(JsonElement type) => type.ValueKind switch
    {
        JsonValueKind.Array => type.EnumerateArray().Any(IsJob),
        JsonValueKind.String => type.GetString() is "JobPosting" or "https://schema.org/JobPosting",
        _ => false,
    };

    private static string Text(JsonElement job, string field) =>
        job.TryGetProperty(field, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? AdvertReader.Visible(value.GetString()!) : "";

    [GeneratedRegex("""<script\b[^>]*?\stype\s*=\s*["']application/ld\+json["'][^>]*>(?<json>.*?)</script\s*>""",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant, 300)]
    private static partial Regex Data();
}
