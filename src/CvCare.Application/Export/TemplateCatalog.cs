using CvCare.Application.Ports;
using CvCare.Domain.Tailoring;

namespace CvCare.Application.Export;

/// <summary>Reusable layouts carry typography and section order, never a previous CV's words.</summary>
public static class TemplateCatalog
{
    public static IReadOnlyList<Template> BuiltIn { get; } =
    [
        new("Classic", PaperStyle.Classic),
        new("Modern", PaperStyle.Modern),
        new("Technical", new PaperStyle
        {
            Typeface = Typeface.Sans, Header = HeaderStyle.Classic, Headings = HeadingStyle.Bar,
            Skills = SkillLayout.Separated, Marker = Marker.Square, Accent = "#214C94", Spacing = 4,
        }) { Order = ["Summary", "Skills", "Experience", "Projects", "Education"] },
        new("Executive", new PaperStyle
        {
            Typeface = Typeface.Serif, Header = HeaderStyle.Center, Headings = HeadingStyle.Capitals,
            Accent = "#562843", Points = 12, Spacing = 7, Marker = Marker.Dash,
        }),
        new("Compact", new PaperStyle
        {
            Typeface = Typeface.Sans, Header = HeaderStyle.Classic, Headings = HeadingStyle.Plain,
            Accent = "#252B33", Points = 10, Spacing = 2,
        }),
        new("Graduate", new PaperStyle
        {
            Header = HeaderStyle.Center, Headings = HeadingStyle.Rule, Accent = "#365733",
            Skills = SkillLayout.Separated,
        }) { Order = ["Summary", "Education", "Projects", "Skills", "Experience"] },
        new("Editorial", new PaperStyle
        {
            Columns = Columns.Right, Header = HeaderStyle.Rule, Headings = HeadingStyle.Bar,
            Skills = SkillLayout.List, Marker = Marker.Dash, Accent = "#933A21", Spacing = 6,
        }),
        new("Portfolio", new PaperStyle
        {
            Header = HeaderStyle.Banner, Headings = HeadingStyle.Plain, Accent = "#493B81",
            Skills = SkillLayout.Separated, Marker = Marker.Square, Typeface = Typeface.Sans,
        }) { Order = ["Summary", "Projects", "Experience", "Skills", "Education"] },
    ];

    public static Template Default(Preferences preferences) =>
        preferences.Templates.Concat(BuiltIn).FirstOrDefault(t => IsDefault(preferences, t))
        ?? new Template("My default", preferences.DefaultStyle)
        {
            Order = preferences.DefaultOrder,
            Sidebar = preferences.DefaultSidebar,
        };

    public static bool IsDefault(Preferences preferences, Template template) =>
        preferences.DefaultStyle == template.Style && preferences.DefaultOrder.SequenceEqual(template.Order)
        && preferences.DefaultSidebar.SequenceEqual(template.Sidebar);

    public static Preferences WithDefault(Preferences preferences, Template template) => preferences with
    {
        DefaultStyle = template.Style,
        DefaultOrder = template.Order,
        DefaultSidebar = template.Sidebar,
    };

    public static string Description(Template template) => template.Name switch
    {
        "Classic" => "Single column with fine rules and serif headings",
        "Modern" => "Teal banner with a left skills sidebar",
        "Technical" => "Skills first, with blue section markers",
        "Executive" => "Centred heading and generous serif type",
        "Compact" => "Tight spacing for a longer work history",
        "Graduate" => "Education and projects before employment",
        "Editorial" => "Right sidebar with terracotta headings",
        "Portfolio" => "Projects first under a violet banner",
        _ => $"{template.Style.Size} · {template.Style.Typeface} · {template.Style.Points} pt",
    };
}
