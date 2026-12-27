namespace CvCare.Desktop.Look;

/// <summary>Text fields that don't look like a form.</summary>
internal static class Fields
{
    extension(Element<Command> field)
    {
        /// <summary>No box round it: the words look as they will read, and the ring shows which are being edited.</summary>
        public Element<Command> Bare() => field.Fill(ColorF.Transparent).Border(0, ColorF.Transparent).PadX(4);
    }
}
