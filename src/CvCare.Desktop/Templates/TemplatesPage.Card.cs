using CvCare.Application.Export;
using CvCare.Desktop.Components;
using CvCare.Desktop.Look;
using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Templates;

public sealed partial class TemplatesPage
{
    private void Card(Template template, bool custom)
    {
        bool on = template.Name == _choice.Name && template.SameLayout(_choice);
        using (Row(id: template.Name).Gap(8).ItemsCenter())
        {
            using (Row(id: "choose", role: Role.Button, label: template.Name).OnClick(ChooseCommand(template))
                .Gap(14).Pad(12).Grow().ItemsCenter().Radius(Colors.CardRadius)
                .Fill(on ? Colors.App<Shades>().AccentSoft : Colors.Surface)
                .Border(1, on ? Colors.Accent : Colors.Border).HoverFill(Colors.Hover))
            {
                CurrentUi.Miniature(template.Style);
                using (Column().Share().Gap(4))
                {
                    using (Row().Gap(6).ItemsCenter().WrapItems())
                    {
                        Text(template.Name).Bold().Wrap().Shrink();
                        if (IsDefault(template))
                        {
                            Badge("Default", NoticeKind.Neutral);
                        }
                    }

                    Text(custom ? Format($"{template.Style.Size} · {template.Style.Typeface} · {template.Style.Points} pt")
                        : TemplateCatalog.Description(template)).Small().Muted().Wrap();
                }

                if (on)
                {
                    Icon(Icons.Check, role: Role.Decoration).Size(18).KeepSize().TextColor(Colors.AccentText);
                }
            }

            if (custom)
            {
                Button(Symbols.Bin, AskRemoveCommand(template), ButtonKind.Ghost, label: $"Remove {template.Name}")
                    .Disabled(_saving).Tooltip("Remove this template");
            }
        }
    }
}
