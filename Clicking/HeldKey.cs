namespace SimpleClickIt.Clicking;

/// <summary>
/// Reads a hotkey that can be Alt, Ctrl or Shift by itself. Hotkeys can also have those as part of a combination, so alone their own state is read to be sure.
/// </summary>
internal static class HeldKey
{
    /// <summary>The state of a key is only known once it is registered.</summary>
    public static void Register(HotkeyNodeV2 hotkey)
    {
        Input.RegisterKey(hotkey.Value);
        if (IsModifier(hotkey.Value.Key))
            Input.RegisterKey(hotkey.Value.Key);
    }

    public static bool IsDown(HotkeyNodeV2 hotkey) => IsModifier(hotkey.Value.Key) ? Input.IsKeyDown(hotkey.Value.Key) : hotkey.IsPressed();

    public static bool IsModifier(Keys key) => key is Keys.LMenu or Keys.RMenu or Keys.Menu or Keys.LControlKey or Keys.RControlKey or Keys.ControlKey
        or Keys.LShiftKey or Keys.RShiftKey or Keys.ShiftKey;
}
