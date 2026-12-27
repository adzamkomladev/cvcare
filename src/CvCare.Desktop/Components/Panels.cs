namespace CvCare.Desktop.Components;

internal static class Panels
{
    extension(Container<Command> container)
    {
        /// <summary>The one look of a card on a page, so that every page spaces them alike.</summary>
        public Container<Command> AsPanel() => container.Pad(16).Gap(12).FillWidth();
    }
}
