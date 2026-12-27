using CushtyUI.Motion;

namespace CvCare.Desktop.Look;

/// <summary>How the app moves. Everything springs and fades by itself; these are the moments with a say of their own.
/// With the system's reduced motion on, all of it is at once.</summary>
internal static class Moves
{
    private const float Step = 18;
    private static readonly SpringSpec Turn = new(0.30);

    /// <summary>The pill that goes to what was picked: quick, and it lands with a little give.</summary>
    public static SpringSpec Glide { get; } = new(0.36, 0.18);

    /// <summary>The finished CV, growing out of the work that made it.</summary>
    public static SpringSpec Arrive { get; } = new(0.60, 0.12);

    /// <summary>One beat of the heart that shows work going on.</summary>
    public static SpringSpec Beat { get; } = new(0.28, 0.30);

    /// <summary>A page taking another's place from below, or from above on the way back.</summary>
    public static Transition Page(bool onwards) =>
        Transition.Slide(onwards ? TransitionEdge.Bottom : TransitionEdge.Top, Step, Turn);

    /// <summary>A part of a page taking another's place from the side its tab is on.</summary>
    public static Transition Part(bool onwards) =>
        Transition.Slide(onwards ? TransitionEdge.End : TransitionEdge.Start, Step, Turn);
}
