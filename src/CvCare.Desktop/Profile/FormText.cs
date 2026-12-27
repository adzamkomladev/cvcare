namespace CvCare.Desktop.Profile;

/// <summary>Reads what was typed into a form's fields.</summary>
internal static class FormText
{
    public static string Of(TextEditor editor) => editor.Value.Trim();

    public static bool IsBlank(TextEditor editor) => string.IsNullOrWhiteSpace(editor.Value);

    public static string? Required(TextEditor editor, string error) => IsBlank(editor) ? error : null;

    /// <summary>The lines that say something, without the bullets they may have been pasted with.</summary>
    public static IEnumerable<string> Lines(TextEditor editor) => editor.Value
        .Split('\n')
        .Select(line => line.Trim().TrimStart('-', '•', '*', ' ').Trim())
        .Where(line => line.Length > 0);
}
