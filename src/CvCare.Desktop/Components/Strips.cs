using CvCare.Desktop.Look;

namespace CvCare.Desktop.Components;

/// <summary>The one look of whatever is picked from a few, tabs and options alike: plain words, and a soft pill that
/// glides to the one picked. A strip in a row hangs out by its pill's padding, so that its words line up with the
/// words around it.</summary>
internal static class Strips
{
    private static readonly Edges TabHang = new(Start: -16);
    private static readonly Edges OptionHang = new(Start: -12);

    extension(Ui<Command> ui)
    {
        /// <summary>Holds a <c>Tab</c> for each part of the window or of a page.</summary>
        public Container<Command> TabStrip(string name, Axis axis = Axis.Row, bool wrap = false)
        {
            Container<Command> strip = ui.Strip(name).Role(Role.TabList).RovingFocus(Roving.Tabs)
                .TabList(TabLook.Droplet).Direction(axis);
            if (axis != Axis.Row)
            {
                return strip;
            }

            return (wrap ? strip.WrapItems(Wrapping.Balanced) : strip.Scroll(ScrollMode.Horizontal)).Shrink().Margin(TabHang);
        }

        /// <summary>Holds a <c>Segment</c> for each value of a setting.</summary>
        public Container<Command> Options(string name) =>
            ui.Strip(name).Role(Role.RadioGroup).RovingFocus(Roving.Segments).WrapItems().Margin(OptionHang);

        private Container<Command> Strip(string name)
        {
            Container<Command> strip = ui.Row(id: name).Label(name).Gap(2);
            ui.Box(role: Role.Decoration).Absolute(0, 0).Radius(999).Fill(ui.Theme.App<Shades>().AccentSoft)
                .Animate(Moves.Glide).SelectionIndicator();
            return strip;
        }
    }
}
