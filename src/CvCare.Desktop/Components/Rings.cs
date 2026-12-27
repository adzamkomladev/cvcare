using CvCare.Desktop.Look;

namespace CvCare.Desktop.Components;

/// <summary>How far round a ring goes, from 0 to 1, and in what colour.</summary>
internal readonly record struct Arc(ColorF Color, float Share);

/// <summary>Rings that show how much of something is there. What goes in the middle goes in the using.</summary>
internal static class Rings
{
    extension(Ui<Command> ui)
    {
        /// <summary>Arcs that all start at the top, each drawn over the one before it: give the longest first.</summary>
        /// <param name="label">What the ring says, in words: "3 of 5 asked for are shown".</param>
        public Container<Command> Ring(float size, ReadOnlySpan<char> label, params ReadOnlySpan<Arc> arcs)
        {
            float stroke = MathF.Max(3.5f, size / 12);
            Container<Command> ring = ui.Column(role: Role.Image).Label(label).Size(size).KeepSize().Center();
            ColorF track = ui.Theme.Track.WithAlpha(0.5f);
            for (int i = 0; i < arcs.Length; i++)
            {
                Arc arc = arcs[i];
                ui.Box(id: i, role: Role.Decoration).Absolute(0, 0).Size(size)
                    .RingArc(arc.Color, arc.Color, 360 * arc.Share, stroke, i == 0 ? track : default, size / 2)
                    .Animate(Moves.Arrive);
            }

            return ring;
        }
    }
}
