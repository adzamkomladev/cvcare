namespace CvCare.Application.Export;

/// <summary>Decorate only the print copy of contact words. Keep the complete address in the CV and clipboard.</summary>
public static class ContactIcons
{
    // Font Awesome Free Brands 6.7.2. Limit private-use characters to known social marks.
    private static readonly Dictionary<string, char> Sites = new(StringComparer.OrdinalIgnoreCase)
    {
        ["github.com"] = '\uF09B',
        ["linkedin.com"] = '\uF08C',
        ["gitlab.com"] = '\uF296',
        ["bitbucket.org"] = '\uF171',
        ["stackoverflow.com"] = '\uF16C',
        ["codepen.io"] = '\uF1CB',
        ["dev.to"] = '\uF6CC',
        ["kaggle.com"] = '\uF5FA',
        ["behance.net"] = '\uF1B4',
        ["dribbble.com"] = '\uF17D',
        ["medium.com"] = '\uF23A',
        ["x.com"] = '\uE61B',
        ["twitter.com"] = '\uF099',
        ["bsky.app"] = '\uE671',
        ["mastodon.social"] = '\uF4F6',
        ["instagram.com"] = '\uF16D',
        ["facebook.com"] = '\uF09A',
        ["youtube.com"] = '\uF167',
        ["youtu.be"] = '\uF167',
        ["tiktok.com"] = '\uE07B',
        ["twitch.tv"] = '\uF1E8',
        ["pinterest.com"] = '\uF0D2',
        ["reddit.com"] = '\uF1A1',
        ["discord.gg"] = '\uF392',
        ["t.me"] = '\uF2C6',
        ["wa.me"] = '\uF232',
    };

    public static bool IsIcon(char c) => c is >= '\uE000' and <= '\uF8FF'
        && (c is '\uF092' or '\uF0E1' or '\uF39E' || Sites.ContainsValue(c));

    internal static char? ForLink(string word)
    {
        string url = word.Contains("://", StringComparison.Ordinal) ? word : "https://" + word;
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("https" or "http")
            || uri.UserInfo.Length != 0 || !uri.IsDefaultPort || uri.AbsolutePath.Length <= 1 || url.Contains('\\'))
        {
            return null;
        }

        string host = uri.Host;
        if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            host = host[4..];
        }

        return Sites.TryGetValue(host, out char icon) ? icon : null;
    }

    public static void Add(string[] words)
    {
        for (int i = 0; i < words.Length; i++)
        {
            string word = words[i];
            if (!word.Contains('/') || IsIcon(word[0]) || i > 0 && words[i - 1].Length > 0 && IsIcon(words[i - 1][^1]))
            {
                continue;
            }

            if (ForLink(word) is char icon)
            {
                // Prefix before wrapping so a line break cannot separate the icon from its address.
                words[i] = icon + word;
            }
        }
    }
}
