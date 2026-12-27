namespace SimpleClickIt.Clicking;

/// <summary>A key that is either held down, or pressed once for on and again for off.</summary>
internal sealed class ToggleKey
{
    private bool _on;
    private bool _wasDown = true;

    /// <summary>Call this every frame. While the game is not in front, a press belongs to another program and changes nothing.</summary>
    public bool Update(bool toggles, bool isDown, bool gameInFront)
    {
        bool pressed = isDown && !_wasDown && gameInFront;
        // Coming back to the game with the key still down is not a new press.
        _wasDown = isDown || !gameInFront;
        if (!toggles)
        {
            _on = false;
            return isDown && gameInFront;
        }

        _on ^= pressed;
        return _on;
    }
}
