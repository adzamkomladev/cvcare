using CvCare.Domain.Tailoring;

namespace CvCare.Desktop.Components;

/// <summary>Draw the actual header, accent, and column arrangement wherever a layout is selected.</summary>
internal static class TemplateArt
{
    public static void Miniature(this Ui<Command> ui, PaperStyle style)
    {
        ColorF accent = ColorF.FromRgb(Convert.ToUInt32(style.Accent[1..], 16));
        bool banner = style.Header == HeaderStyle.Banner;
        using (ui.Column(role: Role.Decoration).Size(46, 62).KeepSize().Radius(3).Fill(ColorF.White)
            .Border(1, ColorF.FromRgb(0xCCD0D6)).Clip())
        {
            using (ui.Column().FillWidth().Gap(2).Pad(4).Fill(banner ? accent : ColorF.White))
            {
                Align align = style.Header == HeaderStyle.Center ? Align.Center : Align.Start;
                ui.Box(role: Role.Decoration).Size(21, 3).AlignSelf(align).Fill(banner ? ColorF.White : accent);
                ui.Box(role: Role.Decoration).Size(30, 1).AlignSelf(align)
                    .Fill(banner ? ColorF.White : ColorF.FromRgb(0x9AA1AE));
            }

            using (ui.Row().FillWidth().Grow().Gap(3).Pad(4))
            {
                if (style.Columns == Columns.Left)
                {
                    Stripe(ui, accent, true);
                }

                Stripe(ui, accent, false);
                if (style.Columns == Columns.Right)
                {
                    Stripe(ui, accent, true);
                }
            }
        }
    }

    private static void Stripe(Ui<Command> ui, ColorF accent, bool small)
    {
        using (ui.Column(id: small ? 1 : 2).Share(small ? 1 : 2).Gap(3))
        {
            for (int line = 0; line < 9; line++)
            {
                ui.Box(role: Role.Decoration).Id(line).Height(line % 4 == 0 ? 2 : 1).FillWidth()
                    .Fill(line % 4 == 0 ? accent : ColorF.FromRgb(0xA8AEB8));
            }
        }
    }
}
