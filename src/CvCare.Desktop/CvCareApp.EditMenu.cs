namespace CvCare.Desktop;

/// <summary>The menu a right press opens on whatever text field is under it, wherever in the window that is.</summary>
public sealed partial class CvCareApp
{
    private EditMenu? _menu;
    private UiContext? _window;

    /// <param name="Selected">Whether there is something to copy.</param>
    /// <param name="Filled">Whether there is something to select.</param>
    /// <param name="Editable">Whether it is a field that takes text, rather than words that can only be read.</param>
    /// <param name="Pastable">Whether there is something to paste.</param>
    private sealed record EditMenu(bool Selected, bool Filled, bool Editable, bool Pastable);

    private void EditingMenu()
    {
        if (_menu is not { } menu)
        {
            return;
        }

        // The menu leaves the focus in the field: each item is the key it names, pressed for the user.
        using (ContextMenu(label: "Edit").OnDismiss(CloseMenuCommand).KeepsFocus())
        {
            if (menu.Editable)
            {
                Edit("Cut", Keys.X, menu.Selected);
            }

            Edit("Copy", Keys.C, menu.Selected);
            if (menu.Editable)
            {
                Edit("Paste", Keys.V, menu.Pastable);
                MenuSeparator();
                Edit("Select all", Keys.A, menu.Filled);
            }
        }
    }

    private void Edit(string name, int key, bool possible) =>
        MenuItem(name, PressCommand(key), new KeyChord(key, KeyModifiers.Ctrl), id: name).KeepsFocus().Disabled(!possible);

    [Command]
    private void AskMenu()
    {
        SemanticNode? field = SemanticTree?.GetSemantics()
            .FirstOrDefault(node => node.Role is Role.TextField && node.Is(SemanticState.Focused));
        _menu = field is not null
            ? new EditMenu(field.Caret != field.Anchor, field.Value is { Length: > 0 }, !field.Is(SemanticState.ReadOnly),
                ClipboardText().Length > 0 || ClipboardImage() is not null)
            : HasTextSelection ? new EditMenu(true, true, false, false) : null;
    }

    [Command]
    private void CloseMenu() => _menu = null;

    [Command]
    private void Press(int key)
    {
        _menu = null;
        _window?.PostEvent(new PlatformEvent { Kind = PlatformEventKind.KeyDown, Key = key, Modifiers = KeyModifiers.Ctrl });
        _window?.PostEvent(new PlatformEvent { Kind = PlatformEventKind.KeyUp, Key = key });
    }
}
