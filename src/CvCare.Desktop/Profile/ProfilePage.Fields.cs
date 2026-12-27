namespace CvCare.Desktop.Profile;

/// <summary>The fields every part of the profile is made from.</summary>
public sealed partial class ProfilePage
{
    private const float OneColumn = 720;

    // Two fields side by side, or one over the other when there isn't the room.
    private Container<Command> Pair(string id) =>
        Row(id: id).Gap(16).ItemsStart().Direction(Below(OneColumn) ? Axis.Column : Axis.Row);

    private void Input(string label, TextEditor editor, string? hint = null, string? error = null)
    {
        bool stacked = Below(OneColumn);
        using (Field(label, error, hint, id: label).FillWidth(stacked).Share(!stacked))
        {
            TextField(editor).MinHeight(40).OnChange(TouchedCommand);
        }
    }

    private void Lines(string label, TextEditor editor, string hint, float height = 110)
    {
        using (Field(label, null, hint, id: label).FillWidth())
        {
            TextField(editor).MinHeight(height).PadY(10).OnChange(TouchedCommand);
        }
    }
}
